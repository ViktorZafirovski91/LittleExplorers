import 'dart:async';
import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';
import 'package:http/http.dart' as http;

import '../../core/api_client.dart';
import 'models.dart';
import 'release_cache.dart';

enum ContentFailure { offline, unavailable, integrity }

class ContentException implements Exception {
  const ContentException(this.failure);
  final ContentFailure failure;
  @override
  String toString() => 'ContentException($failure)';
}

/// A release ready to read. [revalidation] completes when the background check for a newer version is done (it only
/// updates the cache; the release in use stays pinned, so lists do not shift under a child).
class LoadedRelease {
  const LoadedRelease(this.release, this.tier, {this.fromCache = false, this.revalidation});
  final Release release;
  final ReleaseTier tier;
  final bool fromCache;
  final Future<void>? revalidation;
}

/// Source of releases for the learning screens (ADR-0007 section 1). Faked in widget tests.
abstract class ContentRepository {
  /// The cached release when there is one (normal path, works offline), else a download. [refresh] skips the cache shortcut
  /// (pull-to-refresh). With [signedIn] the entitled full release is preferred and the public catalog is the fallback.
  Future<LoadedRelease> loadRelease(String language, {required bool signedIn, bool refresh = false});

  /// Deletes cached premium text; called on sign-out.
  Future<void> clearEntitled();
}

/// Downloads `GET /content/releases/{language}/latest[/full]`, checks the checksum over the raw bytes, caches them.
/// The ES256 signature is stored with the release but not verified yet: that needs a crypto dependency and the public key
/// shipped in the app build (ADR-0004 addendum, F07), neither of which exists today.
class ApiContentRepository implements ContentRepository {
  ApiContentRepository(this._api, this._cache);
  final ApiClient _api;
  final ReleaseCache _cache;

  /// Bumped on sign-out; a download that started before it must not write premium text afterwards.
  int _epoch = 0;

  @override
  Future<void> clearEntitled() {
    _epoch++;
    return _cache.deleteFull();
  }

  @override
  Future<LoadedRelease> loadRelease(String language, {required bool signedIn, bool refresh = false}) async {
    if (!refresh) {
      final cached = await _readCached(language, signedIn);
      if (cached != null) {
        final revalidation = _fetchBest(language, signedIn).then<void>((_) {}, onError: (Object _) {});
        return LoadedRelease(cached.release, cached.tier, fromCache: true, revalidation: revalidation);
      }
    }
    return _fetchBest(language, signedIn);
  }

  Future<LoadedRelease> _fetchBest(String language, bool signedIn) async {
    if (signedIn) {
      try {
        final full = await _fetchTier(language, ReleaseTier.full);
        if (full != null) return full;
      } on ContentException {
        // No entitled copy reachable (offline, server trouble): the public catalog is the fallback below.
      }
    }
    final catalog = await _fetchTier(language, ReleaseTier.catalog);
    return catalog ?? (throw const ContentException(ContentFailure.unavailable));
  }

  /// Null when the server says the family may not read this tier (401/403 on `/full`).
  Future<LoadedRelease?> _fetchTier(String language, ReleaseTier tier) async {
    final epoch = _epoch;
    final cached = await _readTier(language, tier);
    final path = '/content/releases/$language/latest${tier == ReleaseTier.full ? '/full' : ''}';
    final RawResponse response;
    try {
      response = await _api.getRaw(path,
          auth: tier == ReleaseTier.full, headers: {if (cached != null) 'If-None-Match': '"${cached.checksum}"'});
    } on SocketException {
      return _orCached(cached, tier, ContentFailure.offline);
    } on http.ClientException {
      return _orCached(cached, tier, ContentFailure.offline);
    }

    if (response.status == 304 && cached != null) return LoadedRelease(cached.release, tier, fromCache: true);
    if (tier == ReleaseTier.full && (response.status == 401 || response.status == 403)) {
      await _cache.delete(language, tier); // no longer entitled: premium text must not stay on the device
      return null;
    }
    if (response.status != 200) return _orCached(cached, tier, ContentFailure.unavailable);

    final checksum = sha256.convert(response.bytes).toString();
    final etag = response.headers['etag']?.replaceAll('"', '').replaceFirst('W/', '');
    if (etag == null || etag != checksum) return _orCached(cached, tier, ContentFailure.integrity);
    final Release release;
    try {
      release = _parse(response.bytes);
    } on Object {
      return _orCached(cached, tier, ContentFailure.integrity);
    }
    // A genuine but older release (replay) never replaces what we hold (ADR-0004: reject a lower version).
    if (cached != null && release.version < cached.release.version) {
      return LoadedRelease(cached.release, tier, fromCache: true);
    }
    if (tier == ReleaseTier.full && epoch != _epoch) return null; // signed out meanwhile: keep premium text off the disk
    try {
      await _cache.write(
        language,
        tier,
        CachedRelease(
          version: release.version,
          checksum: checksum,
          bytes: response.bytes,
          signature: response.headers['x-release-signature'],
          keyId: response.headers['x-release-key-id'],
        ),
      );
    } on FileSystemException {
      // A cache that cannot be written must not fail the load; the release in hand is still good.
    }
    return LoadedRelease(release, tier);
  }

  LoadedRelease? _orCached(_Entry? cached, ReleaseTier tier, ContentFailure failure) =>
      cached == null ? throw ContentException(failure) : LoadedRelease(cached.release, tier, fromCache: true);

  /// Full copy if this family has one, else the catalog copy.
  Future<_Entry?> _readCached(String language, bool signedIn) async =>
      (signedIn ? await _readTier(language, ReleaseTier.full) : null) ?? await _readTier(language, ReleaseTier.catalog);

  /// Re-hashes what is on disk; a copy that does not match its checksum or does not parse is dropped.
  Future<_Entry?> _readTier(String language, ReleaseTier tier) async {
    final stored = await _cache.read(language, tier);
    if (stored == null) return null;
    try {
      if (sha256.convert(stored.bytes).toString() == stored.checksum) {
        return _Entry(stored.checksum, _parse(stored.bytes), tier);
      }
    } on Object {
      // fall through: treated as corrupt
    }
    await _cache.delete(language, tier);
    return null;
  }

  Release _parse(Uint8List bytes) => Release.fromJson(jsonDecode(utf8.decode(bytes)) as Map<String, dynamic>);
}

class _Entry {
  const _Entry(this.checksum, this.release, this.tier);
  final String checksum;
  final Release release;
  final ReleaseTier tier;
}
