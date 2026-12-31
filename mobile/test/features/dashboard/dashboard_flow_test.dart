import 'package:flutter/semantics.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/dashboard/dashboard_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';
import '../../support/fake_repository.dart';

/// F05 mobile slice M1 widget flow: gate (AC6), own family only (AC1), numbers (AC2), export/delete reach (AC5).
final now = DateTime.utc(2026, 12, 10, 12);

/// Serves progress per profile id and records which ids were requested.
class RecordingLearning extends FakeLearningRepository {
  final progressById = <String, Progress>{};
  final favoritesById = <String, List<String>>{};
  final progressRequests = <String>[];
  final favoriteRequests = <String>[];

  @override
  Future<Progress> progress(String profileId) async {
    progressRequests.add(profileId);
    if (failure != null) throw failure!;
    return progressById[profileId] ?? const Progress();
  }

  @override
  Future<List<String>> favorites(String profileId) async {
    favoriteRequests.add(profileId);
    if (failure != null) throw failure!;
    return favoritesById[profileId] ?? const [];
  }
}

FakeContentRepository content() => FakeContentRepository(releases: {
      'en': releaseOf(
        'en',
        1,
        [
          questionJson('q1'),
          questionJson('q2', category: 'c2'),
          questionJson('q3'),
          questionJson('q4'),
          questionJson('q-locked', free: false, locked: true),
        ],
        categories: [
          {'id': 'c1', 'slug': 'space', 'name': 'Space'},
          {'id': 'c2', 'slug': 'earth', 'name': 'Earth'},
        ],
      ),
    });

RecordingLearning seededApi() {
  const quiz = QuizScore(attempts: 2, total: 3, bestCorrect: 3, latestCorrect: 2);
  DateTime ago(int days) => now.subtract(Duration(days: days));
  return RecordingLearning()
    ..progressById['p1'] = Progress(questions: [
      QuestionProgress(questionId: 'q1', openCount: 2, meaningfullyViewedAt: ago(2), lastOpenedAt: ago(2), quiz: quiz),
      QuestionProgress(questionId: 'q2', openCount: 1, meaningfullyViewedAt: ago(10), lastOpenedAt: ago(10)),
      QuestionProgress(questionId: 'q3', openCount: 1, lastOpenedAt: ago(40)), // opened only
    ])
    ..favoritesById['p1'] = ['q-locked', 'q1', 'unknown-id']
    // A profile that is not in this family: its data must never be requested or shown.
    ..progressById['p-other'] = Progress(questions: [QuestionProgress(questionId: 'q1', openCount: 9, meaningfullyViewedAt: ago(1), lastOpenedAt: ago(1))]);
}

Future<SessionController> openProfiles(WidgetTester tester, RecordingLearning api, {bool withDashboard = true}) async {
  tester.view.physicalSize = const Size(800, 4000); // tall: every card is built without scrolling
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final repo = FakeAccountsRepository(pin: '4821', signedIn: true, profileLimit: 3);
  repo.profiles
    ..add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'en'))
    ..add(const ChildProfile(id: 'p2', displayName: 'Moon', avatar: 'owl', ageBand: '8-10', appLanguage: 'en', learningLanguage: 'en'));
  final session = SessionController(repo, localeStore: MemoryLocaleStore('en'));
  await session.start();
  await tester.pumpWidget(WhyApp(
    controller: session,
    learning: LearningController(content()),
    activity: ActivityController(api),
    dashboard: withDashboard ? DashboardController(api, now: () => now) : null,
    locale: const Locale('en'),
  ));
  await tester.pumpAndSettle();
  return session;
}

Future<void> openDashboard(WidgetTester tester) async {
  await tester.tap(find.byKey(const Key('open-dashboard')));
  await tester.pumpAndSettle();
  await tester.enterText(find.byKey(const Key('pin-field')), '4821');
  await tester.tap(find.byKey(const Key('pin-submit')));
  await tester.pumpAndSettle();
}

Finder stat(String key, String value) => find.descendant(of: find.byKey(Key(key)), matching: find.text(value));

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('the dashboard is behind the parent gate: nothing is requested or shown before the PIN (AC6)', (tester) async {
    final api = seededApi();
    await openProfiles(tester, api);

    await tester.tap(find.byKey(const Key('open-dashboard')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('pin-field')), findsOneWidget);
    expect(find.byKey(const Key('dash-card-p1')), findsNothing);
    expect(api.progressRequests, isEmpty);

    await tester.enterText(find.byKey(const Key('pin-field')), '4821');
    await tester.tap(find.byKey(const Key('pin-submit')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('dash-card-p1')), findsOneWidget);
  });

  testWidgets('no dashboard button when the dashboard is not wired (existing call sites keep working)', (tester) async {
    await openProfiles(tester, seededApi(), withDashboard: false);
    expect(find.byKey(const Key('open-dashboard')), findsNothing);
    expect(find.byKey(const Key('open-settings')), findsOneWidget);
  });

  testWidgets('one card per own child; only the family\'s profile ids are requested (AC1)', (tester) async {
    final api = seededApi();
    await openProfiles(tester, api);
    await openDashboard(tester);

    expect(find.byKey(const Key('dash-card-p1')), findsOneWidget);
    expect(find.byKey(const Key('dash-card-p2')), findsOneWidget);
    expect(find.byKey(const Key('dash-card-p-other')), findsNothing);
    expect(api.progressRequests.toSet(), {'p1', 'p2'});
    expect(api.favoriteRequests.toSet(), {'p1', 'p2'});
    expect(api.progressRequests, isNot(contains('p-other')));
    expect(api.favoriteRequests, isNot(contains('p-other')));
  });

  testWidgets('numbers match the seeded progress and follow the period selector (AC2)', (tester) async {
    await openProfiles(tester, seededApi());
    await openDashboard(tester);

    // Default: 7 days.
    expect(stat('dash-explored-p1', '1'), findsOneWidget);
    expect(stat('dash-quizzes-p1', '1'), findsOneWidget);
    expect(stat('dash-categories-p1', '1'), findsOneWidget);
    expect(find.textContaining('Last activity: 2026-12-0'), findsOneWidget);

    await tapKey(tester, 'period-month');
    expect(stat('dash-explored-p1', '2'), findsOneWidget);
    expect(stat('dash-quizzes-p1', '1'), findsOneWidget);
    expect(stat('dash-categories-p1', '2'), findsOneWidget);

    await tapKey(tester, 'period-all');
    expect(stat('dash-explored-p1', '2'), findsOneWidget); // q3 was opened but not meaningfully viewed
    expect(stat('dash-categories-p1', '2'), findsOneWidget);
  });

  testWidgets('favourites show titles (locked premium title only) and quizzes show "x of y"', (tester) async {
    await openProfiles(tester, seededApi());
    await openDashboard(tester);

    expect(find.byKey(const Key('dash-fav-p1-q-locked')), findsOneWidget);
    expect(find.text('Title q-locked'), findsOneWidget);
    expect(find.byKey(const Key('dash-fav-p1-q1')), findsOneWidget);
    expect(find.byKey(const Key('dash-fav-p1-unknown-id')), findsNothing);
    expect(find.descendant(of: find.byKey(const Key('dash-quiz-p1-q1')), matching: find.text('2 of 3')), findsOneWidget);
  });

  testWidgets('a child without activity gets an empty state, not zeros', (tester) async {
    await openProfiles(tester, seededApi());
    await openDashboard(tester);

    expect(find.byKey(const Key('dash-empty-p2')), findsOneWidget);
    expect(find.byKey(const Key('dash-explored-p2')), findsNothing);
    expect(find.byKey(const Key('dash-no-favorites-p2')), findsOneWidget);
    expect(find.byKey(const Key('dash-no-quizzes-p2')), findsOneWidget);
    expect(find.text('No activity yet.'), findsOneWidget);
  });

  testWidgets('a failed load shows a retry for that child and recovers', (tester) async {
    final api = seededApi()..failure = const ApiException(ApiFailure.network);
    await openProfiles(tester, api);
    await openDashboard(tester);
    expect(find.byKey(const Key('dash-failed-p1')), findsOneWidget);
    expect(find.byKey(const Key('dash-explored-p1')), findsNothing);

    api.failure = null;
    await tapKey(tester, 'dash-retry-p1');
    expect(find.byKey(const Key('dash-failed-p1')), findsNothing);
    expect(stat('dash-explored-p1', '1'), findsOneWidget);
  });

  // D7: the pencil on a dashboard card is the only other route to ProfileFormScreen (besides the profiles screen, tested in
  // accounts_flow_test); it must ask for the PIN when none was verified in this session.
  testWidgets('D7: the dashboard pencil asks for the PIN: wrong PIN and cancel block, the correct PIN opens the form', (tester) async {
    final session = await openProfiles(tester, seededApi());
    await openDashboard(tester);
    session.pinEnsured = false; // e.g. a new session without a verified PIN

    await tapKey(tester, 'dash-edit-p1');
    expect(find.byKey(const Key('pin-field')), findsOneWidget);
    await tester.enterText(find.byKey(const Key('pin-field')), '0000');
    await tester.tap(find.byKey(const Key('pin-submit')));
    await tester.pumpAndSettle();
    expect(find.text('Wrong PIN.'), findsOneWidget);
    expect(find.byKey(const Key('profile-name')), findsNothing);
    await tapKey(tester, 'pin-cancel');
    expect(find.byKey(const Key('profile-name')), findsNothing);

    await tapKey(tester, 'dash-edit-p1');
    await tester.enterText(find.byKey(const Key('pin-field')), '4821');
    await tester.tap(find.byKey(const Key('pin-submit')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('profile-name')), findsOneWidget);
  });

  testWidgets('edit profile, export and account deletion are reachable within three taps (R3, R6, AC5)', (tester) async {
    await openProfiles(tester, seededApi());
    await openDashboard(tester); // tap 1 (+ PIN)

    await tapKey(tester, 'dash-edit-p1'); // existing profile form (names, languages)
    expect(find.byKey(const Key('profile-name')), findsOneWidget);
    await tester.pageBack();
    await tester.pumpAndSettle();

    await tapKey(tester, 'dash-export'); // tap 2
    expect(find.byKey(const Key('export-prepare')), findsOneWidget); // tap 3 prepares the export
    await tester.pageBack();
    await tester.pumpAndSettle();

    await tapKey(tester, 'dash-account-settings'); // tap 2
    expect(find.byKey(const Key('delete-account')), findsOneWidget); // tap 3 starts the deletion
  });

  testWidgets('the dashboard is not part of the child view', (tester) async {
    final session = await openProfiles(tester, seededApi());
    await tester.tap(find.byKey(const Key('profile-Sunny')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('pin-field')), '4821'); // first entry into child mode asks for the PIN
    await tester.tap(find.byKey(const Key('pin-submit')));
    await tester.pumpAndSettle();
    expect(session.mode, SessionMode.child);
    expect(find.byKey(const Key('open-dashboard')), findsNothing);
  });

  testWidgets('phone: Settings on the profiles screen asks for the PIN every time, even after it was verified in this run (the portal does not: see portal_dashboard_test)', (tester) async {
    final session = await openProfiles(tester, seededApi());
    await openDashboard(tester); // verifies the PIN
    expect(session.pinEnsured, isTrue);
    await tester.pageBack();
    await tester.pumpAndSettle();
    await tapKey(tester, 'open-settings');
    expect(find.byKey(const Key('pin-field')), findsOneWidget);
  });

  testWidgets('mobile card semantics: each line is its own node (TalkBack reads name, numbers, favourites and quizzes separately); one live region', (tester) async {
    final handle = tester.ensureSemantics();
    await openProfiles(tester, seededApi());
    await openDashboard(tester);
    String label(String key) => tester.getSemantics(find.byKey(Key(key))).label;
    // The three numbers sit in one container node, one line each; the card itself is not one merged label.
    expect(label('dash-explored-p1'), allOf(contains('Questions explored: 1'), contains('Quizzes finished: 1'), contains('Categories explored: 1')));
    expect(label('dash-last-p1'), startsWith('Last activity'));
    expect(tester.getSemantics(find.text('Sunny')).label, 'Sunny');
    expect(tester.getSemantics(find.byKey(const Key('dash-fav-p1-q1'))).label, contains('Title q1'));
    expect(tester.getSemantics(find.byKey(const Key('dash-quiz-p1-q1'))).label, allOf(contains('Title q1'), contains('2 of 3')));
    expect(tester.getSemantics(find.byKey(const Key('dash-empty-p2'))).label, isNotEmpty);
    var live = 0;
    void walk(SemanticsNode n) {
      if (n.getSemanticsData().flagsCollection.isLiveRegion) live++;
      n.visitChildren((c) {
        walk(c);
        return true;
      });
    }
    walk(tester.getSemantics(find.byType(Scaffold).first));
    expect(live, 1);
    handle.dispose();
  });
}
