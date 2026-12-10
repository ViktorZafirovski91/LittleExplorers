import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/learning/content_repository.dart';
import 'package:little_explorers/features/learning/release_cache.dart';

import '../../support/content_fixtures.dart';

/// Scripted server: each path answers from [handlers]; every request is logged as "METHOD path auth if-none-match".
class Server {
  final handlers = <String, http.Response Function(http.Request)>{};
  final log = <String>[];
  bool offline = false;

  MockClient get client => MockClient((request) async {
        log.add('${request.url.path} ${request.headers['Authorization'] != null ? 'auth' : 'anon'} ${request.headers['If-None-Match'] ?? '-'}');
        if (offline) throw const SocketException('offline');
        final handler = handlers[request.url.path];
        return handler == null ? http.Response('', 404) : handler(request);
      });

  void serve(String path, Map<String, dynamic> json, {String? etag, Map<String, String> headers = const {}}) {
    final bytes = bytesOf(json);
    handlers['/api/v1$path'] = (r) {
      final tag = '"${etag ?? checksumOf(bytes)}"';
      if (r.headers['If-None-Match'] == tag) return http.Response('', 304, headers: {'etag': tag});
      return http.Response.bytes(bytes, 200, headers: {'etag': tag, 'content-type': 'application/json', ...headers});
    };
  }
}

const catalogPath = '/content/releases/mk/latest';
const fullPath = '/content/releases/mk/latest/full';

({ApiContentRepository repo, Server server, MemoryReleaseCache cache, MemoryTokenStore tokens}) setup({bool signedToken = true}) {
  final server = Server();
  final tokens = MemoryTokenStore();
  if (signedToken) tokens.write(const Tokens(access: 'a', refresh: 'r'));
  final cache = MemoryReleaseCache();
  final repo = ApiContentRepository(ApiClient(baseUrl: 'http://test', tokens: tokens, client: server.client), cache);
  return (repo: repo, server: server, cache: cache, tokens: tokens);
}

void main() {
  signOutRaceTest();
  final free = questionJson('q1');
  final locked = questionJson('q2', free: false, locked: true);
  final premium = questionJson('q2', free: false);

  test('anonymous load downloads the catalog without a token, checks the checksum and caches it', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free, locked]), headers: {'x-release-signature': 'sig', 'x-release-key-id': 'k1'});

    final loaded = await s.repo.loadRelease('mk', signedIn: false);

    expect(loaded.tier, ReleaseTier.catalog);
    expect(loaded.release.questions.map((q) => q.hasText), [true, false]);
    expect(s.server.log, ['/api/v1$catalogPath anon -']); // no bearer, no /full
    final stored = (await s.cache.read('mk', ReleaseTier.catalog))!;
    expect(stored.version, 1);
    expect(stored.signature, 'sig'); // kept for later verification (F07)
    expect(stored.keyId, 'k1');
  });

  test('a body that does not match its ETag is rejected and never cached', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free]), etag: 'deadbeef');

    await expectLater(s.repo.loadRelease('mk', signedIn: false),
        throwsA(isA<ContentException>().having((e) => e.failure, 'failure', ContentFailure.integrity)));
    expect(await s.cache.read('mk', ReleaseTier.catalog), isNull);
  });

  test('a missing ETag counts as unverifiable', () async {
    final s = setup();
    s.server.handlers['/api/v1$catalogPath'] = (_) => http.Response.bytes(bytesOf(releaseJson('mk', 1, [free])), 200);
    await expectLater(s.repo.loadRelease('mk', signedIn: false), throwsA(isA<ContentException>()));
  });

  test('a tampered body with a stale checksum falls back to the cached copy', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free]));
    await s.repo.loadRelease('mk', signedIn: false);
    s.server.serve(catalogPath, releaseJson('mk', 2, [free]), etag: 'deadbeef');

    final loaded = await s.repo.loadRelease('mk', signedIn: false, refresh: true);

    expect(loaded.release.version, 1);
    expect(loaded.fromCache, isTrue);
  });

  test('cache hit is served first, revalidated in the background and sends If-None-Match; the pinned release stays', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free]));
    await s.repo.loadRelease('mk', signedIn: false);
    s.server.serve(catalogPath, releaseJson('mk', 2, [free, questionJson('q3')]));

    final loaded = await s.repo.loadRelease('mk', signedIn: false);
    expect(loaded.fromCache, isTrue);
    expect(loaded.release.version, 1);
    await loaded.revalidation;

    expect(s.server.log.last, startsWith('/api/v1$catalogPath anon "'));
    expect((await s.cache.read('mk', ReleaseTier.catalog))!.version, 2); // applied on the next launch
    expect((await s.repo.loadRelease('mk', signedIn: false)).release.version, 2);
  });

  test('304 keeps the cached release', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free]));
    await s.repo.loadRelease('mk', signedIn: false);
    final loaded = await s.repo.loadRelease('mk', signedIn: false, refresh: true);
    expect(loaded.fromCache, isTrue);
    expect(loaded.release.version, 1);
  });

  test('offline: cache is the normal path; no cache means an offline failure', () async {
    final s = setup();
    s.server.offline = true;
    await expectLater(s.repo.loadRelease('mk', signedIn: false),
        throwsA(isA<ContentException>().having((e) => e.failure, 'failure', ContentFailure.offline)));

    s.server.offline = false;
    s.server.serve(catalogPath, releaseJson('mk', 1, [free]));
    await s.repo.loadRelease('mk', signedIn: false);
    s.server.offline = true;
    final loaded = await s.repo.loadRelease('mk', signedIn: false, refresh: true);
    expect(loaded.release.version, 1);
    expect(loaded.fromCache, isTrue);
  });

  test('an older genuine release never replaces a newer cached one (replay)', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 5, [free]));
    await s.repo.loadRelease('mk', signedIn: false);
    s.server.serve(catalogPath, releaseJson('mk', 4, [free]));

    final loaded = await s.repo.loadRelease('mk', signedIn: false, refresh: true);

    expect(loaded.release.version, 5);
    expect((await s.cache.read('mk', ReleaseTier.catalog))!.version, 5);
  });

  test('a cached file that no longer matches its checksum is dropped and downloaded again', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free]));
    await s.repo.loadRelease('mk', signedIn: false);
    final good = (await s.cache.read('mk', ReleaseTier.catalog))!;
    await s.cache.write('mk', ReleaseTier.catalog,
        CachedRelease(version: 1, checksum: good.checksum, bytes: bytesOf(releaseJson('mk', 1, [questionJson('evil')]))));

    final loaded = await s.repo.loadRelease('mk', signedIn: false);

    expect(loaded.fromCache, isFalse);
    expect(loaded.release.questions.single.id, 'q1');
  });

  test('signed in: the entitled full release is used and cached as its own tier', () async {
    final s = setup();
    s.server.serve(fullPath, releaseJson('mk', 1, [free, premium]));
    s.server.serve(catalogPath, releaseJson('mk', 1, [free, locked]));

    final loaded = await s.repo.loadRelease('mk', signedIn: true);

    expect(loaded.tier, ReleaseTier.full);
    expect(loaded.release.questions.every((q) => q.hasText), isTrue);
    expect(s.server.log, ['/api/v1$fullPath auth -']);
    expect(await s.cache.read('mk', ReleaseTier.full), isNotNull);
    expect(await s.cache.read('mk', ReleaseTier.catalog), isNull);
  });

  test('signed in but not entitled (403): falls back to the catalog and removes any cached full copy', () async {
    final s = setup();
    s.server.serve(catalogPath, releaseJson('mk', 1, [free, locked]));
    s.server.handlers['/api/v1$fullPath'] = (_) => http.Response('{}', 403);
    await s.cache.write('mk', ReleaseTier.full,
        CachedRelease(version: 1, checksum: checksumOf(bytesOf(releaseJson('mk', 1, [free, premium]))), bytes: bytesOf(releaseJson('mk', 1, [free, premium]))));

    final loaded = await s.repo.loadRelease('mk', signedIn: true, refresh: true);

    expect(loaded.tier, ReleaseTier.catalog);
    expect(loaded.release.questions.last.hasText, isFalse);
    expect(await s.cache.read('mk', ReleaseTier.full), isNull);
  });

  test('clearEntitled removes cached premium text but keeps the public catalog', () async {
    final s = setup();
    s.server.serve(fullPath, releaseJson('mk', 1, [free, premium]));
    s.server.serve(catalogPath, releaseJson('mk', 1, [free, locked]));
    await s.repo.loadRelease('mk', signedIn: true);
    await s.repo.loadRelease('mk', signedIn: false, refresh: true);

    await s.repo.clearEntitled();

    expect(await s.cache.read('mk', ReleaseTier.full), isNull);
    expect(await s.cache.read('mk', ReleaseTier.catalog), isNotNull);
  });

  test('a 404 (no release published) is "unavailable", not offline', () async {
    final s = setup();
    await expectLater(s.repo.loadRelease('mk', signedIn: false),
        throwsA(isA<ContentException>().having((e) => e.failure, 'failure', ContentFailure.unavailable)));
  });

  group('FileReleaseCache', () {
    late Directory dir;
    setUp(() => dir = Directory.systemTemp.createTempSync('release_cache_test'));
    tearDown(() => dir.deleteSync(recursive: true));

    test('round-trips bytes, keeps tiers apart and deleteFull only removes the full tier', () async {
      final cache = FileReleaseCache(dir);
      final bytes = bytesOf(releaseJson('mk', 3, [free]));
      final entry = CachedRelease(version: 3, checksum: checksumOf(bytes), bytes: bytes, signature: 's', keyId: 'k');
      await cache.write('mk', ReleaseTier.catalog, entry);
      await cache.write('mk', ReleaseTier.full, entry);

      final read = (await cache.read('mk', ReleaseTier.catalog))!;
      expect(read.bytes, bytes);
      expect(read.version, 3);
      expect(read.signature, 's');
      expect(await cache.read('en', ReleaseTier.catalog), isNull);

      await cache.deleteFull();
      expect(await cache.read('mk', ReleaseTier.full), isNull);
      expect(await cache.read('mk', ReleaseTier.catalog), isNotNull);
    });

    test('a damaged file reads as empty', () async {
      File('${dir.path}/release_mk.catalog.json').writeAsStringSync('{not json');
      expect(await FileReleaseCache(dir).read('mk', ReleaseTier.catalog), isNull);
    });
  });
}

void signOutRaceTest() {
  test('a full download that finishes after sign-out is not written to disk', () async {
    final s = setup();
    final bytes = bytesOf(releaseJson('mk', 1, [questionJson('q1'), questionJson('q2', free: false)]));
    s.server.handlers['/api/v1/content/releases/mk/latest/full'] = (_) {
      s.repo.clearEntitled(); // sign-out happens while the response is on its way
      return http.Response.bytes(bytes, 200, headers: {'etag': '"${checksumOf(bytes)}"'});
    };
    s.server.serve('/content/releases/mk/latest', releaseJson('mk', 1, [questionJson('q1'), questionJson('q2', free: false, locked: true)]));

    await s.repo.loadRelease('mk', signedIn: true, refresh: true);

    expect(await s.cache.read('mk', ReleaseTier.full), isNull);
  });
}
