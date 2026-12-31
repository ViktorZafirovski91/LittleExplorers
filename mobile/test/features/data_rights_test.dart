import 'package:little_explorers/features/learning/activity_controller.dart';
import 'dart:convert';

import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/accounts/accounts_repository.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/accounts/ui_helpers.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:material_ui/material_ui.dart';

import '../support/content_fixtures.dart';
import '../support/fake_repository.dart';
import '../support/fake_learning.dart';

/// F01-R6: data export and cancel-deletion screens, plus the repository calls behind them.
Future<void> openSettings(WidgetTester tester, FakeAccountsRepository repo, {Locale locale = const Locale('en')}) async {
  repo.signedIn = true;
  final controller = SessionController(repo, localeStore: MemoryLocaleStore(locale.languageCode));
  await controller.start();
  await tester.pumpWidget(WhyApp(controller: controller, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository()), locale: locale));
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(const Key('open-settings')));
  await tester.pumpAndSettle();
  await tester.enterText(find.byKey(const Key('pin-field')), '4821');
  await tester.tap(find.byKey(const Key('pin-submit')));
  await tester.pumpAndSettle();
}

void main() {
  group('screens', () {
    testWidgets('export shows the family data and copies it to the clipboard', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821');
      repo.profiles.add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'en'));
      await openSettings(tester, repo);
      await tester.tap(find.byKey(const Key('export-data')));
      await tester.pumpAndSettle();
      expect(repo.exportCount, 0, reason: 'nothing is fetched until the parent asks');

      await tester.tap(find.byKey(const Key('export-prepare')));
      await tester.pumpAndSettle();
      expect(repo.exportCount, 1);
      expect(find.byKey(const Key('export-text')), findsOneWidget);
      expect(find.textContaining('parent@example.test'), findsOneWidget);
      expect(find.textContaining('Sunny'), findsOneWidget);

      String? copied;
      tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, (call) async {
        if (call.method == 'Clipboard.setData') copied = (call.arguments as Map)['text'] as String;
        return null;
      });
      addTearDown(() => tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.platform, null));
      await tester.tap(find.byKey(const Key('export-copy')));
      await tester.pumpAndSettle();
      expect(copied, contains('parent@example.test'));
      expect(find.text('Copied.'), findsOneWidget);
    });

    testWidgets('export failure shows an error and can be retried', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821')..exportError = const ApiException(ApiFailure.network);
      await openSettings(tester, repo);
      await tester.tap(find.byKey(const Key('export-data')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('export-prepare')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('export-error')), findsOneWidget);
      expect(find.byKey(const Key('export-text')), findsNothing);

      repo.exportError = null;
      await tester.tap(find.byKey(const Key('export-prepare')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('export-error')), findsNothing);
      expect(find.byKey(const Key('export-text')), findsOneWidget);
    });

    testWidgets('cancel deletion calls the server and confirms', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821')..deleted = true;
      await openSettings(tester, repo);
      await tester.tap(find.byKey(const Key('cancel-deletion')));
      await tester.pumpAndSettle();
      expect(repo.cancelCount, 1);
      expect(repo.deleted, isFalse);
      expect(find.textContaining('it is cancelled'), findsOneWidget);
    });

    testWidgets('cancel deletion failure shows the error', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821')
        ..deleted = true
        ..cancelError = const ApiException(ApiFailure.network);
      await openSettings(tester, repo);
      await tester.tap(find.byKey(const Key('cancel-deletion')));
      await tester.pumpAndSettle();
      expect(find.textContaining("Can't reach the server"), findsOneWidget);
    });

    testWidgets('cancel is offered only while a deletion is pending, with the scheduled date', (tester) async {
      final none = FakeAccountsRepository(pin: '4821');
      await openSettings(tester, none);
      expect(none.statusCount, 1);
      expect(find.byKey(const Key('cancel-deletion')), findsNothing);
      expect(find.byKey(const Key('delete-account')), findsOneWidget);
    });

    testWidgets('a pending deletion shows cancel with the date, and it disappears once cancelled', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821')
        ..deleted = true
        ..deletionScheduledFor = DateTime(2027, 2, 14, 12);
      await openSettings(tester, repo);
      expect(find.byKey(const Key('cancel-deletion')), findsOneWidget);
      expect(find.textContaining('Feb 14, 2027'), findsOneWidget);
      await tester.tap(find.byKey(const Key('cancel-deletion')));
      await tester.pumpAndSettle();
      expect(repo.cancelCount, 1);
      expect(find.byKey(const Key('cancel-deletion')), findsNothing);
    });

    testWidgets('if the status call fails nothing destructive or confusing is shown', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821')
        ..deleted = true
        ..statusError = const ApiException(ApiFailure.network);
      await openSettings(tester, repo);
      expect(find.byKey(const Key('cancel-deletion')), findsNothing);
      expect(find.byKey(const Key('change-pin')), findsOneWidget, reason: 'the rest of Settings still works');
    });

    testWidgets('a new note replaces the one still showing instead of queueing behind it', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821')..deleted = true;
      await openSettings(tester, repo);
      showNote(ScaffoldMessenger.of(tester.element(find.byKey(const Key('change-pin')))), 'first note', duration: const Duration(seconds: 10));
      await tester.pump();
      await tester.tap(find.byKey(const Key('cancel-deletion')));
      await tester.pump();
      await tester.pump(const Duration(milliseconds: 600));
      expect(find.textContaining('it is cancelled'), findsOneWidget);
      expect(find.text('first note'), findsNothing);
    });

    testWidgets('after requesting deletion the sign-in screen explains how to cancel', (tester) async {
      final repo = FakeAccountsRepository(pin: '4821');
      await openSettings(tester, repo);
      await tester.tap(find.byKey(const Key('delete-account')));
      await tester.pumpAndSettle();
      await tester.enterText(find.byKey(const Key('delete-password')), 'Correct-Horse-9');
      await tester.tap(find.byKey(const Key('delete-account-confirm')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
      expect(find.textContaining('Cancel account deletion'), findsOneWidget);
    });

    testWidgets('the new screens are localised in Macedonian', (tester) async {
      await openSettings(tester, FakeAccountsRepository(pin: '4821')..deleted = true, locale: const Locale('mk'));
      expect(find.textContaining('закажан за бришење'), findsOneWidget);
      expect(find.text('Извези ги податоците на семејството'), findsOneWidget);
      expect(find.text('Откажи го бришењето на профилот'), findsOneWidget);
      await tester.tap(find.byKey(const Key('export-data')));
      await tester.pumpAndSettle();
      expect(find.text('Подготви извоз'), findsOneWidget);
    });
  });

  group('repository', () {
    ApiAccountsRepository repoFor(MockClient mock) {
      final tokens = MemoryTokenStore()..write(const Tokens(access: 'a1', refresh: 'r1'));
      return ApiAccountsRepository(ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock), tokens);
    }

    test('exportFamilyData fetches /family/export and pretty-prints the JSON', () async {
      final seen = <String>[];
      final repo = repoFor(MockClient((r) async {
        seen.add('${r.method} ${r.url.path}');
        return http.Response(jsonEncode({'account': {'email': 'a@b.test'}, 'profiles': <Object>[]}), 200);
      }));
      final text = await repo.exportFamilyData();
      expect(seen, ['GET /api/v1/family/export']);
      expect(text, contains('\n  "account"'));
      expect(jsonDecode(text), {'account': {'email': 'a@b.test'}, 'profiles': <Object>[]});
    });

    test('exportFamilyData maps failures to ApiException', () async {
      final repo = repoFor(MockClient((r) async => http.Response('', 429)));
      await expectLater(repo.exportFamilyData(), throwsA(isA<ApiException>().having((e) => e.failure, 'failure', ApiFailure.rateLimited)));
      final empty = repoFor(MockClient((r) async => http.Response('', 200)));
      await expectLater(empty.exportFamilyData(), throwsA(isA<ApiException>().having((e) => e.failure, 'failure', ApiFailure.unknown)));
    });

    test('accountStatus reads /account/status and parses the schedule', () async {
      final seen = <String>[];
      final repo = repoFor(MockClient((r) async {
        seen.add('${r.method} ${r.url.path}');
        return http.Response(jsonEncode({'emailConfirmed': true, 'deletionPending': true, 'deletionScheduledFor': '2027-02-14T10:00:00Z', 'pinSet': true}), 200);
      }));
      final s = await repo.accountStatus();
      expect(seen, ['GET /api/v1/account/status']);
      expect(s.deletionPending, isTrue);
      expect(s.deletionScheduledFor!.toUtc(), DateTime.utc(2027, 2, 14, 10));
      final idle = await repoFor(MockClient((r) async => http.Response(jsonEncode({'deletionPending': false, 'deletionScheduledFor': null}), 200))).accountStatus();
      expect(idle.deletionPending, isFalse);
      expect(idle.pinSet, isTrue, reason: 'unknown counts as set: the gate asks');
      expect((await repoFor(MockClient((r) async => http.Response(jsonEncode({'deletionPending': false, 'pinSet': false}), 200))).accountStatus()).pinSet, isFalse);
      expect(idle.deletionScheduledFor, isNull);
    });

    test('accountStatus failures throw ApiException', () async {
      await expectLater(repoFor(MockClient((r) async => http.Response('', 500))).accountStatus(), throwsA(isA<ApiException>()));
      await expectLater(repoFor(MockClient((r) async => http.Response('', 200))).accountStatus(), throwsA(isA<ApiException>()));
    });

    test('cancelAccountDeletion posts to /family/delete/cancel', () async {
      final seen = <String>[];
      final repo = repoFor(MockClient((r) async {
        seen.add('${r.method} ${r.url.path}');
        return http.Response('', 204);
      }));
      await repo.cancelAccountDeletion();
      expect(seen, ['POST /api/v1/family/delete/cancel']);
      final failing = repoFor(MockClient((r) async => http.Response('', 500)));
      await expectLater(failing.cancelAccountDeletion(), throwsA(isA<ApiException>()));
    });
  });
}
