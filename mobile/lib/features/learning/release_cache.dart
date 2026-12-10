import 'dart:convert';
import 'dart:io';
import 'dart:typed_data';

/// Which artifact of a release is stored: the public catalog or the entitled full payload (ADR-0007 section 2).
enum ReleaseTier { catalog, full }

/// A stored release: the exact bytes the server sent (so the checksum can be re-checked), plus its checksum and headers.
class CachedRelease {
  const CachedRelease({required this.version, required this.checksum, required this.bytes, this.signature, this.keyId});
  final int version;

  /// Lower-case hex SHA-256 of [bytes] (the server's ETag without quotes).
  final String checksum;
  final Uint8List bytes;

  /// Kept so a later task (F07) can verify against a public key shipped in the app (ADR-0004 addendum).
  final String? signature;
  final String? keyId;
}

/// On-device store for releases. MVP is a file per language and tier; F07 replaces it without touching callers.
abstract class ReleaseCache {
  Future<CachedRelease?> read(String language, ReleaseTier tier);
  Future<void> write(String language, ReleaseTier tier, CachedRelease release);
  Future<void> delete(String language, ReleaseTier tier);

  /// Removes every entitled (full) release, e.g. on sign-out, so premium text does not outlive the session.
  Future<void> deleteFull();
}

class MemoryReleaseCache implements ReleaseCache {
  final Map<String, CachedRelease> entries = {};
  static String _key(String language, ReleaseTier tier) => '$language.${tier.name}';

  @override
  Future<CachedRelease?> read(String language, ReleaseTier tier) async => entries[_key(language, tier)];
  @override
  Future<void> write(String language, ReleaseTier tier, CachedRelease release) async => entries[_key(language, tier)] = release;
  @override
  Future<void> delete(String language, ReleaseTier tier) async => entries.remove(_key(language, tier));
  @override
  Future<void> deleteFull() async => entries.removeWhere((k, _) => k.endsWith('.${ReleaseTier.full.name}'));
}

/// One JSON envelope per file: `{version, checksum, signature, keyId, body}` with the release text as a string,
/// so the stored bytes are exactly what was hashed. Writes go to a temp file first, so a crash never leaves half a release.
class FileReleaseCache implements ReleaseCache {
  FileReleaseCache(this.directory);
  final Directory directory;

  File _file(String language, ReleaseTier tier) => File('${directory.path}/release_$language.${tier.name}.json');

  @override
  Future<CachedRelease?> read(String language, ReleaseTier tier) async {
    final file = _file(language, tier);
    try {
      if (!await file.exists()) return null;
      final json = jsonDecode(await file.readAsString()) as Map<String, dynamic>;
      return CachedRelease(
        version: json['version'] as int,
        checksum: json['checksum'] as String,
        bytes: Uint8List.fromList(utf8.encode(json['body'] as String)),
        signature: json['signature'] as String?,
        keyId: json['keyId'] as String?,
      );
    } on Object {
      // A damaged cache file is treated as empty; the next load downloads again.
      return null;
    }
  }

  @override
  Future<void> write(String language, ReleaseTier tier, CachedRelease release) async {
    await directory.create(recursive: true);
    final file = _file(language, tier);
    // Unique name: a refresh and a background revalidation may write the same entry at once.
    final temp = File('${file.path}.${DateTime.now().microsecondsSinceEpoch}.tmp');
    await temp.writeAsString(jsonEncode({
      'version': release.version,
      'checksum': release.checksum,
      'signature': release.signature,
      'keyId': release.keyId,
      'body': utf8.decode(release.bytes),
    }));
    await temp.rename(file.path);
  }

  @override
  Future<void> delete(String language, ReleaseTier tier) async {
    final file = _file(language, tier);
    if (await file.exists()) await file.delete();
  }

  @override
  Future<void> deleteFull() async {
    if (!await directory.exists()) return;
    await for (final entry in directory.list()) {
      if (entry is File && entry.path.endsWith('.${ReleaseTier.full.name}.json')) await entry.delete();
    }
  }
}
