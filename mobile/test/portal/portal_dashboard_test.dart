import 'package:flutter/services.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/dashboard/dashboard_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:little_explorers/portal/portal_routes.dart';
import 'package:material_ui/material_ui.dart';

import '../features/dashboard/dashboard_flow_test.dart' show RecordingLearning, content, now, seededApi, stat, tapKey;
import '../features/dashboard/report_picker_flow_test.dart' show FakeReports;
import '../support/content_fixtures.dart';
import '../support/fake_repository.dart';

/// F05-R7 web half: the dashboard is the portal's landing screen once the account has a child profile (ADR-0014).
const sizes = <String, Size>{'phone 360': Size(360, 2400), 'tablet 768': Size(768, 2400), 'desktop 1280': Size(1280, 2400)};

class PortalHarness {
  PortalHarness(this.session, this.api, this.content);
  final SessionController session;
  final RecordingLearning api;
  final FakeContentRepository content;
}

Future<PortalHarness> pumpPortalDashboard(WidgetTester tester, RecordingLearning api,
    {Size size = const Size(1280, 2400), int profiles = 2, String route = '/', String lang = 'en', String? pin = '4821'}) async {
  tester.view.physicalSize = size;
  tester.view.devicePixelRatio = 1;
  tester.platformDispatcher.defaultRouteNameTestValue = route;
  addTearDown(() {
    tester.view.reset();
    tester.platformDispatcher.clearDefaultRouteNameTestValue();
  });
  final repo = FakeAccountsRepository(pin: pin, signedIn: true, profileLimit: 3);
  if (profiles > 0) repo.profiles.add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'en'));
  if (profiles > 1) repo.profiles.add(const ChildProfile(id: 'p2', displayName: 'Moon', avatar: 'owl', ageBand: '8-10', appLanguage: 'en', learningLanguage: 'en'));
  final session = SessionController(repo, localeStore: MemoryLocaleStore(lang), skipLanguagePicker: true, deviceLocale: lang);
  await session.start();
  final c = content();
  await tester.pumpWidget(const SizedBox());
  await tester.pumpWidget(WhyApp(
    controller: session,
    learning: LearningController(c),
    activity: ActivityController(api, reports: FakeReports()),
    dashboard: DashboardController(api, now: () => now),
    portal: true,
  ));
  await tester.pumpAndSettle();
  return PortalHarness(session, api, c);
}

Future<void> enterPin(WidgetTester tester) async {
  await tester.enterText(find.byKey(const Key('pin-field')), '4821');
  await tester.tap(find.byKey(const Key('pin-submit')));
  await tester.pumpAndSettle();
}

void main() {
  test('the dashboard route is recognised and carries nothing else', () {
    expect(PortalRoutes.isDashboard('/dashboard'), isTrue);
    expect(PortalRoutes.isDashboard('/dashboard?x=1'), isTrue);
    expect(PortalRoutes.isDashboard('/dashboard-evil'), isFalse);
    expect(PortalRoutes.isDashboard('/'), isFalse);
    expect(PortalRoutes.isLanding('/dashboard'), isFalse); // not a token landing route
  });

  for (final e in sizes.entries) {
    testWidgets('portal lands on the dashboard with one card per child at ${e.key}, no overflow', (tester) async {
      final api = seededApi();
      await pumpPortalDashboard(tester, api, size: e.value);
      expect(find.byKey(const Key('dash-card-p1')), findsOneWidget);
      expect(find.byKey(const Key('dash-card-p2')), findsOneWidget);
      expect(find.byKey(const Key('open-dashboard')), findsNothing);
      expect(find.byKey(const Key('add-profile')), findsNothing); // that is the profiles screen
      expect(stat('dash-explored-p1', '1'), findsOneWidget);
      expect(stat('dash-quizzes-p1', '1'), findsOneWidget);
      expect(stat('dash-categories-p1', '1'), findsOneWidget);
      expect(find.byKey(const Key('dash-fav-p1-q1')), findsOneWidget);
      expect(find.byKey(const Key('dash-quiz-p1-q1')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  }

  testWidgets('the window switch changes the numbers (7 / 30 / all days)', (tester) async {
    await pumpPortalDashboard(tester, seededApi());
    expect(stat('dash-explored-p1', '1'), findsOneWidget);
    await tapKey(tester, 'period-month');
    expect(stat('dash-explored-p1', '2'), findsOneWidget);
    expect(stat('dash-categories-p1', '2'), findsOneWidget);
    await tapKey(tester, 'period-all');
    expect(stat('dash-explored-p1', '2'), findsOneWidget);
    await tapKey(tester, 'period-week');
    expect(stat('dash-explored-p1', '1'), findsOneWidget);
  });

  testWidgets('only the family\'s own profile ids are requested', (tester) async {
    final api = seededApi();
    await pumpPortalDashboard(tester, api);
    expect(api.progressRequests.toSet(), {'p1', 'p2'});
    expect(api.favoriteRequests.toSet(), {'p1', 'p2'});
  });

  testWidgets('empty state for a child without activity; no lock icon (catalog titles only)', (tester) async {
    await pumpPortalDashboard(tester, seededApi());
    expect(find.byKey(const Key('dash-empty-p2')), findsOneWidget);
    expect(find.byKey(const Key('dash-fav-p1-q-locked')), findsOneWidget);
    expect(find.byIcon(Icons.lock_outline), findsNothing);
  });

  testWidgets('the portal reads the public catalog only (no premium text in the page)', (tester) async {
    final o = await pumpPortalDashboard(tester, seededApi());
    expect(o.content.signedInRequests, everyElement(isFalse));
    expect(o.content.signedInRequests, isNotEmpty);
  });

  testWidgets('error state offers a retry that recovers', (tester) async {
    final api = seededApi()..failure = const ApiException(ApiFailure.network);
    await pumpPortalDashboard(tester, api);
    expect(find.byKey(const Key('dash-failed-p1')), findsOneWidget);
    api.failure = null;
    await tapKey(tester, 'dash-retry-p1');
    expect(stat('dash-explored-p1', '1'), findsOneWidget);
  });

  testWidgets('no profiles: the profiles screen invites to add a child; once one exists the dashboard takes over', (tester) async {
    final o = await pumpPortalDashboard(tester, seededApi(), profiles: 0, pin: null);
    expect(find.byKey(const Key('add-profile')), findsOneWidget);
    expect(find.byKey(const Key('dash-card-p1')), findsNothing);
    await o.session.saveProfile(const ProfileDraft(displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'en'));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('add-profile')), findsNothing);
    expect(find.byType(Card), findsOneWidget);
  });

  group('parent gate (consistent with the profiles screen, D7)', () {
    testWidgets('editing a child asks for the PIN first', (tester) async {
      await pumpPortalDashboard(tester, seededApi());
      await tapKey(tester, 'dash-edit-p1');
      expect(find.byKey(const Key('pin-field')), findsOneWidget);
      expect(find.byKey(const Key('profile-save')), findsNothing);
      await enterPin(tester);
      expect(find.byKey(const Key('profile-save')), findsOneWidget);
    });

    testWidgets('settings, export and account deletion entries ask for the PIN; a wrong PIN stays out', (tester) async {
      await pumpPortalDashboard(tester, seededApi());
      for (final key in ['open-settings', 'dash-export', 'dash-account-settings']) {
        await tapKey(tester, key);
        expect(find.byKey(const Key('pin-field')), findsOneWidget, reason: key);
        await tester.enterText(find.byKey(const Key('pin-field')), '0000');
        await tester.tap(find.byKey(const Key('pin-submit')));
        await tester.pumpAndSettle();
        expect(find.byKey(const Key('pin-field')), findsOneWidget, reason: '$key wrong PIN');
        await tester.tap(find.text('Cancel'));
        await tester.pumpAndSettle();
        expect(find.byKey(const Key('dash-card-p1')), findsOneWidget);
      }
    });

    testWidgets('managing profiles reaches the profiles screen, whose add button is gated', (tester) async {
      await pumpPortalDashboard(tester, seededApi());
      await tapKey(tester, 'portal-manage-profiles');
      expect(find.byKey(const Key('add-profile')), findsOneWidget);
      await tapKey(tester, 'add-profile');
      expect(find.byKey(const Key('pin-field')), findsOneWidget);
    });

    testWidgets('sign-out is one tap and returns to sign-in', (tester) async {
      final o = await pumpPortalDashboard(tester, seededApi());
      await tapKey(tester, 'portal-sign-out');
      expect(o.session.mode, SessionMode.signedOut);
      expect(find.byKey(const Key('login-submit')), findsOneWidget);
    });
  });

  testWidgets('report-a-problem picker opens from the card', (tester) async {
    await pumpPortalDashboard(tester, seededApi());
    await tapKey(tester, 'dash-report-p1');
    expect(find.byKey(const Key('report-picker-search')), findsOneWidget);
    expect(find.byKey(const Key('report-q-q1')), findsOneWidget);
  });

  testWidgets('/dashboard route shows the dashboard when signed in', (tester) async {
    await pumpPortalDashboard(tester, seededApi(), route: '/dashboard');
    expect(find.byKey(const Key('dash-card-p1')), findsOneWidget);
  });

  testWidgets('semantics: period group is labelled, numbers sit in a live region, cards have headings, keyboard reaches the chips', (tester) async {
    final handle = tester.ensureSemantics();
    await pumpPortalDashboard(tester, seededApi());
    expect(find.bySemanticsLabel('Show activity for'), findsOneWidget);
    expect(tester.getSemantics(find.byKey(const Key('dash-explored-p1'))).label, contains(': 1'));
    expect(tester.getSemantics(find.byKey(const Key('period-month'))), matchesSemantics(isButton: true, hasTapAction: true, isFocusable: true, hasFocusAction: true, hasSelectedState: true, hasEnabledState: true, isEnabled: true, label: '30 days'));
    // Keyboard: Tab reaches the period chips and Enter selects.
    bool onMonth() => FocusManager.instance.primaryFocus?.context?.findAncestorWidgetOfExactType<ChoiceChip>()?.key == const Key('period-month');
    for (var i = 0; i < 12 && !onMonth(); i++) {
      await tester.sendKeyEvent(LogicalKeyboardKey.tab);
      await tester.pump();
    }
    expect(onMonth(), isTrue);
    await tester.sendKeyEvent(LogicalKeyboardKey.enter);
    await tester.pumpAndSettle();
    expect(stat('dash-explored-p1', '2'), findsOneWidget);
    handle.dispose();
  });

  testWidgets('Macedonian strings on the dashboard', (tester) async {
    await pumpPortalDashboard(tester, seededApi(), lang: 'mk');
    expect(find.text('Семејна табла'), findsWidgets);
    expect(find.byTooltip('Детски профили'), findsOneWidget);
  });
}
