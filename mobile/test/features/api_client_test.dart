import 'dart:convert';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/accounts/accounts_repository.dart';
import 'package:little_explorers/features/accounts/models.dart';

void main() {
  test('adds the bearer token and refreshes once after a 401', () async {
    final seen = <String>[];
    var profileCalls = 0;
    final mock = MockClient((request) async {
      seen.add('${request.method} ${request.url.path} ${request.headers['Authorization'] ?? '-'}');
      if (request.url.path.endsWith('/auth/refresh')) {
        expect(jsonDecode(request.body), {'refreshToken': 'r1'});
        return http.Response(jsonEncode({'accessToken': 'a2', 'refreshToken': 'r2'}), 200);
      }
      profileCalls++;
      return profileCalls == 1 ? http.Response('', 401) : http.Response('[]', 200);
    });
    final tokens = MemoryTokenStore()..write(const Tokens(access: 'a1', refresh: 'r1'));
    final api = ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock);

    final response = await api.get('/profiles');

    expect(response.status, 200);
    expect(seen, ['GET /api/v1/profiles Bearer a1', 'POST /api/v1/auth/refresh -', 'GET /api/v1/profiles Bearer a2']);
    expect((await tokens.read())!.access, 'a2');
  });

  test('clears the session when the refresh token is rejected', () async {
    final mock = MockClient((request) async => http.Response('', 401));
    final tokens = MemoryTokenStore()..write(const Tokens(access: 'a1', refresh: 'r1'));
    final api = ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock);

    final response = await api.get('/profiles');

    expect(response.status, 401);
    expect(await tokens.read(), isNull);
  });

  test('repository maps 409 to limitReached and PIN statuses to results', () async {
    final mock = MockClient((request) async {
      switch (request.url.path) {
        case '/api/v1/profiles':
          return http.Response(jsonEncode({'detail': 'limit'}), 409);
        case '/api/v1/family/pin/verify':
          final pin = (jsonDecode(request.body) as Map)['pin'];
          return http.Response('', {'1111': 204, '2222': 403, '3333': 429, '4444': 409}[pin]!);
      }
      return http.Response('', 404);
    });
    final tokens = MemoryTokenStore();
    final repo = ApiAccountsRepository(ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock), tokens);

    const draft = ProfileDraft(displayName: 'A', avatar: 'fox', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'mk');
    await expectLater(repo.createProfile(draft), throwsA(isA<ApiException>().having((e) => e.failure, 'failure', ApiFailure.limitReached)));
    expect(await repo.verifyPin('1111'), PinResult.ok);
    expect(await repo.verifyPin('2222'), PinResult.wrong);
    expect(await repo.verifyPin('3333'), PinResult.locked);
    expect(await repo.verifyPin('4444'), PinResult.notSet);
  });

  test('sign-in stores the tokens returned by the server', () async {
    final mock = MockClient((request) async =>
        http.Response(jsonEncode({'tokenType': 'Bearer', 'accessToken': 'A', 'expiresIn': 900, 'refreshToken': 'R'}), 200));
    final tokens = MemoryTokenStore();
    final repo = ApiAccountsRepository(ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock), tokens);
    await repo.signIn(email: 'a@b.test', password: 'x');
    expect((await tokens.read())!.refresh, 'R');
    expect(await repo.hasSession(), isTrue);
  });
}
