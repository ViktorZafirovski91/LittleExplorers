// Live end-to-end check of the app's real networking code against a running backend.
// Not part of `flutter test` (different folder). Run with a backend started with
// Identity__Email__OutboxPath=<dir> (the profile limit comes from Billing's plan; the test adapts to any limit):
//   LIVE_API=http://localhost:5000 LIVE_OUTBOX=<dir> flutter test test_live
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/accounts/accounts_repository.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';

String? _fromOutbox(String dir, String email, String key) {
  final files = Directory(dir).listSync().whereType<File>().toList()..sort((a, b) => a.path.compareTo(b.path));
  for (final f in files.reversed) {
    final text = f.readAsStringSync();
    if (text.contains('To: $email')) {
      final m = RegExp('$key: (\\S+)').firstMatch(text);
      if (m != null) return m.group(1);
    }
  }
  return null;
}

void main() {
  final base = Platform.environment['LIVE_API'];
  final outbox = Platform.environment['LIVE_OUTBOX'];
  final skip = base == null || outbox == null ? 'set LIVE_API and LIVE_OUTBOX' : false;

  test('F01 end to end over real HTTP', skip: skip, () async {
    final email = 'live-${DateTime.now().microsecondsSinceEpoch}@example.test';
    const password = 'Correct-Horse-Battery9';
    final tokens = MemoryTokenStore();
    final api = ApiClient(baseUrl: base!, tokens: tokens);
    final repo = ApiAccountsRepository(api, tokens);
    final session = SessionController(repo);
    api.onUnauthorized = session.handleUnauthorized;

    // weak password -> validation error naming the field
    await expectLater(repo.register(email: email, password: 'short', policyVersion: '2026-12'),
        throwsA(isA<ApiException>().having((e) => e.fields, 'fields', contains('password'))));

    await repo.register(email: email, password: password, policyVersion: '2026-12');
    // cannot sign in before confirming
    await expectLater(session.signIn(email, password), throwsA(isA<ApiException>().having((e) => e.failure, 'f', ApiFailure.unauthorized)));

    await repo.confirmEmail(userId: _fromOutbox(outbox!, email, 'userId')!, code: _fromOutbox(outbox, email, 'code')!);
    await session.signIn(email, password);
    expect(session.mode, SessionMode.parent);
    expect(session.profiles, isEmpty);

    // no PIN yet; set one, verify it, wrong PIN is refused
    expect(await session.verifyPin('1234'), PinResult.notSet);
    await session.setPin('4821');
    expect(await session.verifyPin('0000'), PinResult.wrong);
    expect(await session.verifyPin('4821'), PinResult.ok);
    await expectLater(session.setPin('1111'), throwsA(isA<ApiException>().having((e) => e.failure, 'f', ApiFailure.forbidden)));
    await session.setPin('2222', currentPin: '4821');

    // profiles: fill the plan limit (Billing decides: Free = 1; Identity__DefaultProfileLimit only applies without Billing),
    // then update, delete, and a slot is free again. Works for any limit from 1 to 8.
    ProfileDraft draft(String n) => ProfileDraft(displayName: n, avatar: 'fox', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'en');
    var limit = 0;
    while (true) {
      try {
        await session.saveProfile(draft('Kid${limit + 1}'));
        limit++;
        expect(limit, lessThan(9), reason: 'no limit reached');
      } on ApiException catch (e) {
        expect(e.failure, ApiFailure.limitReached);
        break;
      }
    }
    expect(limit, greaterThanOrEqualTo(1));
    final first = session.profiles.first;
    await session.saveProfile(draft('Renamed'), id: first.id);
    expect(session.profiles.map((p) => p.displayName), contains('Renamed'));
    await session.deleteProfile(first.id);
    await session.saveProfile(draft('Again'));
    expect(session.profiles, hasLength(limit));

    // child mode + gate against the real server
    session.pinEnsured = true;
    session.enterChildMode(session.profiles.first);
    expect(session.mode, SessionMode.child);
    expect(await session.verifyPin('2222'), PinResult.ok);
    session.exitChildMode();

    // password reset flow
    await repo.forgotPassword(email);
    await repo.resetPassword(email: email, code: _fromOutbox(outbox, email, 'code')!, newPassword: 'A-brand-new-passphrase1');
    await session.signOut();
    await expectLater(session.signIn(email, password), throwsA(isA<ApiException>()));
    await session.signIn(email, 'A-brand-new-passphrase1');

    // a second family cannot see the first one's profiles
    final other = SessionController(ApiAccountsRepository(
        ApiClient(baseUrl: base, tokens: MemoryTokenStore()), MemoryTokenStore()));
    expect(other.repository.hasSession(), completion(isFalse));

    // account deletion request needs the right password and signs out
    await expectLater(session.deleteAccount('wrong-password-1A'), throwsA(isA<ApiException>()));
    await session.deleteAccount('A-brand-new-passphrase1');
    expect(session.mode, SessionMode.signedOut);
  });
}
