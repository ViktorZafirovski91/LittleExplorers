import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:little_explorers/portal/portal_frame.dart';
import 'package:little_explorers/portal/portal_routes.dart';
import 'package:material_ui/material_ui.dart';

import '../support/content_fixtures.dart';
import '../support/fake_learning.dart';
import '../support/fake_repository.dart';

const sizes = <String, Size>{'phone 360': Size(360, 740), 'tablet 768': Size(768, 1024), 'desktop 1280': Size(1280, 800)};

/// Starts the portal the way the browser does: [route] is what comes after the `#` of the address.
Future<SessionController> pumpPortal(WidgetTester tester, FakeAccountsRepository repo,
    {Size size = const Size(1280, 800), String route = '/', String lang = 'en', bool skipPicker = true}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  tester.platformDispatcher.defaultRouteNameTestValue = route;
  addTearDown(() {
    tester.view.resetPhysicalSize();
    tester.view.resetDevicePixelRatio();
    tester.platformDispatcher.clearDefaultRouteNameTestValue();
  });
  final controller = SessionController(repo, localeStore: MemoryLocaleStore(lang == 'none' ? null : lang), skipLanguagePicker: skipPicker, deviceLocale: lang == 'none' ? 'en' : lang);
  await controller.start();
  await tester.pumpWidget(const SizedBox()); // a fresh navigator when a test starts the portal twice
  await tester.pumpWidget(WhyApp(
    controller: controller,
    learning: LearningController(FakeContentRepository()),
    activity: ActivityController(FakeLearningRepository()),
    portal: true,
  ));
  await tester.pumpAndSettle();
  return controller;
}

void main() {
  group('routes', () {
    test('landing routes are recognised with their query', () {
      expect(PortalRoutes.isLanding('/confirm-email?userId=u&token=t'), isTrue);
      expect(PortalRoutes.isLanding('/reset-password?email=a%2Bb%40x.test&token=t'), isTrue);
      expect(PortalRoutes.isLanding('/'), isFalse);
      expect(PortalRoutes.isLanding('/confirm-email-evil'), isFalse);
      expect(PortalRoutes.isLanding(null), isFalse);
      expect(PortalRoutes.query('/reset-password?email=a%2Bb%40x.test&token=t%26k'), {'email': 'a+b@x.test', 'token': 't&k'});
      expect(PortalRoutes.query('/confirm-email'), isEmpty);
    });
  });

  group('layout at three viewport sizes', () {
    for (final e in sizes.entries) {
      testWidgets('sign-in and register fit without overflow at ${e.key}', (tester) async {
        await pumpPortal(tester, FakeAccountsRepository(), size: e.value);
        expect(find.byKey(const Key('login-submit')), findsOneWidget);
        expect(find.byKey(const Key('login-language')), findsOneWidget); // no first-launch language picker on the portal
        final width = tester.getSize(find.byType(Scaffold).first).width;
        expect(width, lessThanOrEqualTo(portalMaxWidth));
        expect(width, e.value.width < portalMaxWidth ? e.value.width : portalMaxWidth);
        await tester.tap(find.text('Create account'));
        await tester.pumpAndSettle();
        expect(find.byKey(const Key('reg-submit')), findsOneWidget);
        expect(tester.takeException(), isNull);
      });

      testWidgets('profiles list and editor fit at ${e.key}; a tile edits and never enters child mode', (tester) async {
        final repo = FakeAccountsRepository(signedIn: true)
          ..profiles.add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'en'));
        await pumpPortal(tester, repo, size: e.value);
        expect(find.byKey(const Key('portal-child-note')), findsOneWidget);
        expect(find.byKey(const Key('open-dashboard')), findsNothing);
        await tester.tap(find.byKey(const Key('profile-Sunny')));
        await tester.pumpAndSettle();
        expect(find.byKey(const Key('profile-save')), findsOneWidget); // editor, not the child's home
        expect(find.byKey(const Key('pin-field')), findsNothing);
        expect(tester.takeException(), isNull);
      });
    }

    testWidgets('the portal offers sign-out right on the profiles screen', (tester) async {
      final repo = FakeAccountsRepository(signedIn: true);
      await pumpPortal(tester, repo);
      await tester.tap(find.byKey(const Key('portal-sign-out')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
      expect(repo.signedIn, isFalse);
    });

    testWidgets('empty profile list explains where children learn', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(signedIn: true), size: sizes['phone 360']!);
      expect(find.text('No child profiles yet. Add the first one.'), findsOneWidget);
      expect(find.byKey(const Key('portal-child-note')), findsOneWidget);
    });

    testWidgets('Macedonian at tablet width', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), size: sizes['tablet 768']!, lang: 'mk');
      expect(find.text('Прашувај зошто. Дознај затоа што.'), findsOneWidget);
    });
  });

  group('account flow on desktop width', () {
    testWidgets('sign in, add a profile, PIN, export, sign out', (tester) async {
      final repo = FakeAccountsRepository();
      await pumpPortal(tester, repo);
      await tester.enterText(find.byKey(const Key('login-email')), 'parent@example.test');
      await tester.enterText(find.byKey(const Key('login-password')), 'Correct-Horse-9');
      await tester.testTextInput.receiveAction(TextInputAction.done); // Enter in the password field submits
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('add-profile')), findsOneWidget);

      await tester.tap(find.byKey(const Key('add-profile')));
      await tester.pumpAndSettle();
      await tester.enterText(find.byKey(const Key('profile-name')), 'Mila');
      await tester.tap(find.byKey(const Key('profile-save')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('profile-Mila')), findsOneWidget);

      await tester.tap(find.byKey(const Key('open-settings')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('pin-field')), findsOneWidget);
      for (var i = 0; i < 2; i++) { // none set yet: the first entry switches the gate to "create a PIN", the second creates it
        await tester.enterText(find.byKey(const Key('pin-field')), '4821');
        await tester.tap(find.byKey(const Key('pin-submit')));
        await tester.pumpAndSettle();
      }
      expect(repo.pin, '4821');
      expect(find.byKey(const Key('export-data')), findsOneWidget);
      await tester.tap(find.byKey(const Key('export-data')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('export-prepare')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('export-text')), findsOneWidget);
      expect(repo.exportCount, 1);
      // the browser download button exists only where the platform can save files (the browser)
      expect(find.byKey(const Key('export-download')), findsNothing);
      await tester.pageBack();
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('sign-out')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
      expect(repo.signedIn, isFalse);
    });

    testWidgets('export failure shows a live-region error', (tester) async {
      final handle = tester.ensureSemantics();
      final repo = FakeAccountsRepository(signedIn: true, pin: '4821')..exportError = const ApiException(ApiFailure.network);
      await pumpPortal(tester, repo);
      await tester.tap(find.byKey(const Key('open-settings')));
      await tester.pumpAndSettle();
      await tester.enterText(find.byKey(const Key('pin-field')), '4821');
      await tester.tap(find.byKey(const Key('pin-submit')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('export-data')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('export-prepare')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('export-error')), findsOneWidget);
      expect(tester.getSemantics(find.byKey(const Key('export-error'))).flagsCollection.isLiveRegion, isTrue);
      handle.dispose();
    });

    testWidgets('keyboard: Tab moves from email to password and on', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository());
      EditableText field(String key) =>
          tester.widget<EditableText>(find.descendant(of: find.byKey(Key(key)), matching: find.byType(EditableText)));
      await tester.tap(find.byKey(const Key('login-email')));
      await tester.pump();
      expect(field('login-email').focusNode.hasFocus, isTrue);
      await tester.sendKeyEvent(LogicalKeyboardKey.tab);
      await tester.pump();
      expect(field('login-password').focusNode.hasFocus, isTrue);
      await tester.sendKeyEvent(LogicalKeyboardKey.tab);
      await tester.pump();
      expect(field('login-password').focusNode.hasFocus, isFalse); // moved on to the sign-in button, in reading order
    });
  });

  group('email-link landing routes', () {
    testWidgets('confirm link confirms automatically and offers sign-in', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/confirm-email?userId=u1&token=good');
      expect(find.byKey(const Key('confirm-done')), findsOneWidget);
      expect(find.byKey(const Key('login-submit')), findsNothing);
      await tester.tap(find.byKey(const Key('landing-home')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
    });

    for (final e in sizes.entries) {
      testWidgets('confirm landing fits at ${e.key}', (tester) async {
        await pumpPortal(tester, FakeAccountsRepository(), route: '/confirm-email?userId=u1&token=good', size: e.value);
        expect(find.byKey(const Key('confirm-done')), findsOneWidget);
        expect(tester.takeException(), isNull);
      });
    }

    testWidgets('a bad or used token shows the failure, a link without token says it is incomplete', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/confirm-email?userId=u1&token=bad');
      expect(find.byKey(const Key('confirm-failed')), findsOneWidget);
      await pumpPortal(tester, FakeAccountsRepository(), route: '/confirm-email?userId=u1');
      expect(find.byKey(const Key('confirm-incomplete')), findsOneWidget);
    });

    testWidgets('the confirm landing is Macedonian when the browser is', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/confirm-email?userId=u1&token=good', lang: 'mk');
      expect(find.text('Е-поштата е потврдена. Сега можеш да се најавиш.'), findsOneWidget);
    });

    testWidgets('reset link: sets the new password with the token from the link', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/reset-password?email=a%2Bb%40x.test&token=good-reset', size: sizes['tablet 768']!);
      expect(find.textContaining('a+b@x.test'), findsOneWidget);
      await tester.enterText(find.byKey(const Key('reset-password')), 'A-brand-new-passphrase1');
      await tester.tap(find.byKey(const Key('reset-submit')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('reset-done')), findsOneWidget);
      await tester.tap(find.byKey(const Key('landing-home')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
    });

    testWidgets('reset link: weak password and expired token show an error and keep the form', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/reset-password?email=a%40x.test&token=good-reset', size: sizes['phone 360']!);
      await tester.enterText(find.byKey(const Key('reset-password')), 'short');
      await tester.tap(find.byKey(const Key('reset-submit')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('reset-error')), findsOneWidget);
      expect(find.byKey(const Key('reset-submit')), findsOneWidget);
      await pumpPortal(tester, FakeAccountsRepository(), route: '/reset-password?email=a%40x.test&token=old');
      await tester.enterText(find.byKey(const Key('reset-password')), 'A-brand-new-passphrase1');
      await tester.tap(find.byKey(const Key('reset-submit')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('reset-error')), findsOneWidget);
    });

    testWidgets('reset link without a token is reported as incomplete', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/reset-password?email=a%40x.test');
      expect(find.byKey(const Key('reset-incomplete')), findsOneWidget);
      expect(find.byKey(const Key('reset-submit')), findsNothing);
    });

    testWidgets('an unknown route falls back to the normal home', (tester) async {
      await pumpPortal(tester, FakeAccountsRepository(), route: '/nope?x=1');
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
    });
  });
}
