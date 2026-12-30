import 'dart:async';
import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/refresh_lock.dart';
import 'package:little_explorers/core/token_store.dart';

/// Fake server with single-use refresh tokens (ADR-0010): a used token is dead.
class _Server {
  final live = <String>{'r1'};
  final refreshBodies = <String>[];
  var n = 1;
  String access = 'a1';
  Duration refreshDelay = const Duration(milliseconds: 10);
  bool loseResponse = false;

  Future<http.Response> handle(http.Request request) async {
    if (request.url.path.endsWith('/auth/refresh')) {
      final token = (jsonDecode(request.body) as Map)['refreshToken'] as String;
      refreshBodies.add(token);
      await Future<void>.delayed(refreshDelay);
      if (!live.remove(token)) return http.Response('', 401);
      n++;
      access = 'a$n';
      live.add('r$n');
      if (loseResponse) throw http.ClientException('connection lost');
      return http.Response(jsonEncode({'accessToken': access, 'refreshToken': 'r$n'}), 200);
    }
    return request.headers['Authorization'] == 'Bearer $access' ? http.Response('[]', 200) : http.Response('', 401);
  }
}

void main() {
  late _Server server;
  late MemoryTokenStore tokens;
  late int signedOut;
  ApiClient client({RefreshLock? lock, Duration timeout = const Duration(seconds: 5)}) => ApiClient(
      baseUrl: 'http://test', tokens: tokens, client: MockClient(server.handle), onUnauthorized: () => signedOut++,
      refreshLock: lock, refreshTimeout: timeout);

  setUp(() {
    server = _Server();
    tokens = MemoryTokenStore()..write(const Tokens(access: 'a0', refresh: 'r1'));
    signedOut = 0;
  });

  test('QA D12: with only a refresh token (web reload) the client refreshes first and sends no doomed request', () async {
    await tokens.write(const Tokens(access: '', refresh: 'r1'));
    final seen = <String>[];
    final inner = MockClient((request) async {
      seen.add('${request.method} ${request.url.path} ${request.headers['Authorization'] ?? '-'}');
      return server.handle(request);
    });
    final api = ApiClient(baseUrl: 'http://test', tokens: tokens, client: inner, onUnauthorized: () => signedOut++);
    expect((await api.get('/profiles')).status, 200);
    expect(seen.where((e) => e.contains('/profiles')), hasLength(1), reason: 'no unauthenticated first attempt');
    expect(seen.first, 'POST /api/v1/auth/refresh -');
    expect(signedOut, 0);
  });

  test('two requests that 401 together cause exactly one refresh', () async {
    final api = client();
    final results = await Future.wait([api.get('/a'), api.get('/b'), api.get('/c')]);
    expect(results.map((r) => r.status), [200, 200, 200]);
    expect(server.refreshBodies, ['r1']);
    expect((await tokens.read())!.refresh, 'r2');
    expect(signedOut, 0);
  });

  test('a request that 401s after another already refreshed uses the new token without a second refresh', () async {
    final api = client();
    // Slow request: started with a0, its 401 arrives after the refresh by the fast one finished.
    final slowServer = MockClient((request) async {
      if (request.url.path == '/api/v1/slow' && request.headers['Authorization'] == 'Bearer a0') {
        await Future<void>.delayed(const Duration(milliseconds: 100));
        return http.Response('', 401);
      }
      return server.handle(request);
    });
    final slowApi = ApiClient(baseUrl: 'http://test', tokens: tokens, client: slowServer, onUnauthorized: () => signedOut++);
    final slow = slowApi.get('/slow');
    expect((await api.get('/fast')).status, 200); // refreshes r1 -> r2
    expect((await slow).status, 200);
    expect(server.refreshBodies, ['r1']); // never sent the rotated r1 again
    expect(signedOut, 0);
  });

  test('another tab rotated the tokens meanwhile: re-read, no refresh call, retry with the stored token', () async {
    final api = client();
    server.live..clear()..add('r9');
    server.access = 'a9';
    final slow = api.get('/x'); // sent with a0 -> 401 ... but storage changes before the refresh runs
    await tokens.write(const Tokens(access: 'a9', refresh: 'r9')); // the other tab finished
    expect((await slow).status, 200);
    expect(server.refreshBodies, isEmpty);
  });

  test('the new pair is stored before the request is retried', () async {
    Tokens? seenAtRetry;
    final mock = MockClient((request) async {
      if (request.url.path.endsWith('/auth/refresh')) return http.Response(jsonEncode({'accessToken': 'a2', 'refreshToken': 'r2'}), 200);
      if (request.headers['Authorization'] == 'Bearer a2') seenAtRetry = await tokens.read();
      return request.headers['Authorization'] == 'Bearer a2' ? http.Response('[]', 200) : http.Response('', 401);
    });
    await ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock).get('/a');
    expect(seenAtRetry?.refresh, 'r2');
  });

  test('a refresh timeout keeps the stored tokens and does not sign out', () async {
    server.refreshDelay = const Duration(milliseconds: 200);
    final api = client(timeout: const Duration(milliseconds: 20));
    expect((await api.get('/a')).status, 401);
    expect((await tokens.read())!.refresh, 'r1');
    expect(signedOut, 0);
  });

  test('lost refresh response: tokens stay, the later attempt is rejected as reuse and lands on sign-in cleanly', () async {
    server.loseResponse = true;
    final api = client();
    expect((await api.get('/a')).status, 401); // response lost: still holds r1, no crash, no sign-out
    expect((await tokens.read())!.refresh, 'r1');
    expect(signedOut, 0);
    server.loseResponse = false;
    // More than 20 s later the server treats r1 as reuse (family revoked): 401 -> tokens cleared -> sign-in, no loop.
    expect((await api.get('/a')).status, 401);
    expect(await tokens.read(), isNull);
    expect(signedOut, 1);
    expect(server.refreshBodies, ['r1', 'r1']); // one attempt each, no retry loop
    expect((await api.get('/a')).status, 401); // signed out: no further refresh calls
    expect(server.refreshBodies.length, 2);
  });

  test('a rejected refresh does not wipe a newer pair written by another tab', () async {
    final mock = MockClient((request) async {
      if (request.url.path.endsWith('/auth/refresh')) {
        await tokens.write(const Tokens(access: 'a7', refresh: 'r7')); // other tab rotated while we waited
        return http.Response('', 401);
      }
      return request.headers['Authorization'] == 'Bearer a7' ? http.Response('[]', 200) : http.Response('', 401);
    });
    final api = ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock, onUnauthorized: () => signedOut++);
    expect((await api.get('/a')).status, 200);
    expect((await tokens.read())!.refresh, 'r7');
    expect(signedOut, 0);
  });

  test('cross-tab lock serialises refreshes and the second tab reuses the rotated pair', () async {
    final lock = _FakeCrossTabLock();
    final tokensShared = tokens; // both "tabs" share one storage, as sessionStorage copies do not (see ownership test)
    ApiClient tab() => ApiClient(baseUrl: 'http://test', tokens: tokensShared, client: MockClient(server.handle), refreshLock: lock);
    final results = await Future.wait([tab().get('/a'), tab().get('/b')]);
    expect(results.map((r) => r.status), [200, 200]);
    expect(server.refreshBodies, ['r1']);
    expect(lock.maxConcurrent, 1);
  });

  group('TabOwnership (duplicated tab)', () {
    test('fresh tab owns its session; a reload keeps it; a duplicate starts signed out', () async {
      final locks = _FakeTabLocks();
      final original = _MapIdStore();
      var next = 0;
      String id() => 't${++next}';
      expect(await TabOwnership(locks, original, id).ownsStoredSession(), isTrue); // fresh
      final firstId = original.read()!;
      // duplicate: sessionStorage copied, original tab still alive and holding the lock
      final copy = _MapIdStore()..write(firstId);
      expect(await TabOwnership(locks, copy, id).ownsStoredSession(), isFalse);
      expect(copy.read(), isNot(firstId)); // the copy has its own id now
      expect(await TabOwnership(locks, copy, id).ownsStoredSession(), isFalse);
      // reload of the original: its lock was released with the old page
      locks.release(firstId);
      expect(await TabOwnership(locks, original, id).ownsStoredSession(), isTrue);
    });
  });
}

class _FakeCrossTabLock implements RefreshLock {
  Future<void> _tail = Future.value();
  int _running = 0;
  int maxConcurrent = 0;
  @override
  Future<T> synchronized<T>(Future<T> Function() action) {
    final done = Completer<T>();
    _tail = _tail.then((_) async {
      _running++;
      if (_running > maxConcurrent) maxConcurrent = _running;
      try {
        done.complete(await action());
      } catch (e, st) {
        done.completeError(e, st);
      }
      _running--;
    });
    return done.future;
  }
}

class _FakeTabLocks implements TabLocks {
  final held = <String>{};
  void release(String name) => held.remove(name);
  @override
  Future<bool> claimForLifetime(String name) async => held.add(name);
}

class _MapIdStore implements TabIdStore {
  String? _v;
  @override
  String? read() => _v;
  @override
  void write(String id) => _v = id;
}
