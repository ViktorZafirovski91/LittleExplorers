import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/accounts/accounts_repository.dart';
import 'package:little_explorers/features/accounts/models.dart';

// A browser reports a network failure as http.ClientException, not SocketException.
void main() {
  for (final (name, error) in <(String, Object)>[
    ('SocketException', const SocketException('offline')),
    ('http.ClientException', http.ClientException('Failed to fetch')),
  ]) {
    test('accounts: $name maps to ApiFailure.network', () async {
      final tokens = MemoryTokenStore();
      final repo = ApiAccountsRepository(ApiClient(baseUrl: 'http://test', tokens: tokens, client: MockClient((_) async => throw error)), tokens);
      await expectLater(
          repo.signIn(email: 'a@b.test', password: 'x'),
          throwsA(isA<ApiException>().having((e) => e.failure, 'failure', ApiFailure.network)));
    });
  }
}
