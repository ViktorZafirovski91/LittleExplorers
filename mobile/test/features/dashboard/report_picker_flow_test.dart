import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/dashboard/dashboard_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/features/learning/report_repository.dart';
import 'package:little_explorers/main.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';
import '../../support/fake_repository.dart';

/// F05-R5 widget flow: report a problem with a question from the dashboard, per child.
final now = DateTime.utc(2026, 12, 10, 12);

class FakeReports implements ReportRepository {
  FakeReports([this.outcome = ReportOutcome.sent]);
  ReportOutcome outcome;
  final sent = <(String, String, ReportReason)>[];

  @override
  Future<ReportOutcome> submit(String questionId, String locale, ReportReason reason) async {
    sent.add((questionId, locale, reason));
    return outcome;
  }
}

class Api extends FakeLearningRepository {
  final progressById = <String, Progress>{};
  @override
  Future<Progress> progress(String profileId) async => progressById[profileId] ?? const Progress();
  @override
  Future<List<String>> favorites(String profileId) async => const [];
}

Api seededApi() {
  DateTime ago(int days) => now.subtract(Duration(days: days));
  return Api()
    ..progressById['p1'] = Progress(questions: [
      QuestionProgress(questionId: 'q1', openCount: 2, meaningfullyViewedAt: ago(2), lastOpenedAt: ago(2)),
      QuestionProgress(questionId: 'q2', openCount: 1, lastOpenedAt: ago(10)),
      QuestionProgress(questionId: 'q-locked', openCount: 1, lastOpenedAt: ago(1)),
    ])
    ..progressById['p2'] = Progress(questions: [QuestionProgress(questionId: 'q3', openCount: 1, lastOpenedAt: ago(3))]);
}

FakeContentRepository content() => FakeContentRepository(releases: {
      'en': releaseOf('en', 1, [questionJson('q1'), questionJson('q2'), questionJson('q3'), questionJson('q-locked', free: false, locked: true)]),
      'mk': releaseOf('mk', 1, [questionJson('q1', suffix: ' MK'), questionJson('q2', title: 'Зошто небото е сино?')]),
    });

Future<void> openDashboard(WidgetTester tester, {FakeReports? reports, Api? api}) async {
  tester.view.physicalSize = const Size(800, 4000);
  tester.view.devicePixelRatio = 1;
  addTearDown(tester.view.reset);
  final repo = FakeAccountsRepository(pin: '4821', signedIn: true, profileLimit: 3);
  repo.profiles
    ..add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'mk'))
    ..add(const ChildProfile(id: 'p2', displayName: 'Moon', avatar: 'owl', ageBand: '8-10', appLanguage: 'en', learningLanguage: 'en'))
    ..add(const ChildProfile(id: 'p3', displayName: 'Star', avatar: 'owl', ageBand: '8-10', appLanguage: 'en', learningLanguage: 'en'));
  final session = SessionController(repo, localeStore: MemoryLocaleStore('en'));
  await session.start();
  final learningApi = api ?? seededApi();
  await tester.pumpWidget(WhyApp(
    controller: session,
    learning: LearningController(content()),
    activity: ActivityController(learningApi, reports: reports),
    dashboard: DashboardController(learningApi, now: () => now),
    locale: const Locale('en'),
  ));
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(const Key('open-dashboard')));
  await tester.pumpAndSettle();
  await tester.enterText(find.byKey(const Key('pin-field')), '4821');
  await tester.tap(find.byKey(const Key('pin-submit')));
  await tester.pumpAndSettle();
}

Future<void> tapKey(WidgetTester tester, String key) async {
  await tester.tap(find.byKey(Key(key)));
  await tester.pumpAndSettle();
}

void main() {
  testWidgets('one report button per child card; none when reporting is not wired', (tester) async {
    await openDashboard(tester, reports: FakeReports());
    for (final id in ['p1', 'p2', 'p3']) {
      expect(find.byKey(Key('dash-report-$id')), findsOneWidget);
    }
  });

  testWidgets('no report button without a report repository (existing call sites keep working)', (tester) async {
    await openDashboard(tester);
    expect(find.byKey(const Key('dash-card-p1')), findsOneWidget);
    expect(find.byKey(const Key('dash-report-p1')), findsNothing);
  });

  testWidgets('the picker lists only this child\'s opened questions, newest first, titles in the learning language, no locked ones', (tester) async {
    await openDashboard(tester, reports: FakeReports());
    await tapKey(tester, 'dash-report-p1');

    expect(find.text('Title q1 MK'), findsOneWidget); // learning language mk
    expect(find.text('Зошто небото е сино?'), findsOneWidget);
    expect(find.byKey(const Key('report-q-q3')), findsNothing); // opened by p2 only
    expect(find.byKey(const Key('report-q-q-locked')), findsNothing);
    expect(tester.getTopLeft(find.byKey(const Key('report-q-q1'))).dy, lessThan(tester.getTopLeft(find.byKey(const Key('report-q-q2'))).dy));
  });

  testWidgets('tapping a question, then a reason sends one anonymous report in the learning language and shows a tick', (tester) async {
    final reports = FakeReports();
    await openDashboard(tester, reports: reports);
    await tapKey(tester, 'dash-report-p1');

    await tapKey(tester, 'report-q-q1');
    expect(find.byKey(const Key('report-dialog')), findsOneWidget);
    await tapKey(tester, 'report-reason-wrong_fact');

    expect(reports.sent, [('q1', 'mk', ReportReason.wrongFact)]);
    expect(find.text('Thank you! We will have a look.'), findsOneWidget);
    expect(find.byKey(const Key('report-done-q1')), findsOneWidget);
    expect(find.byKey(const Key('report-done-q2')), findsNothing);
  });

  testWidgets('cancelling the reason dialog sends nothing and shows no tick', (tester) async {
    final reports = FakeReports();
    await openDashboard(tester, reports: reports);
    await tapKey(tester, 'dash-report-p1');
    await tapKey(tester, 'report-q-q1');
    await tester.tapAt(const Offset(5, 5)); // dismiss by tapping the barrier
    await tester.pumpAndSettle();

    expect(reports.sent, isEmpty);
    expect(find.byKey(const Key('report-done-q1')), findsNothing);
  });

  testWidgets('too many reports and failures show the reader messages and no tick', (tester) async {
    final reports = FakeReports(ReportOutcome.rateLimited);
    await openDashboard(tester, reports: reports);
    await tapKey(tester, 'dash-report-p1');

    await tapKey(tester, 'report-q-q1');
    await tapKey(tester, 'report-reason-unclear');
    expect(find.text('You have sent a lot of reports. Please try again later.'), findsOneWidget);
    expect(find.byKey(const Key('report-done-q1')), findsNothing);

    reports.outcome = ReportOutcome.failed;
    await tapKey(tester, 'report-q-q1');
    await tapKey(tester, 'report-reason-unclear');
    expect(find.text('That didn\'t work. Check your internet and try again.'), findsOneWidget);
    expect(find.byKey(const Key('report-done-q1')), findsNothing);
    expect(reports.sent.length, 2);
  });

  testWidgets('search narrows the list; no match shows a message', (tester) async {
    await openDashboard(tester, reports: FakeReports());
    await tapKey(tester, 'dash-report-p1');

    await tester.enterText(find.byKey(const Key('report-picker-search')), 'zosto');
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('report-q-q2')), findsOneWidget);
    expect(find.byKey(const Key('report-q-q1')), findsNothing);

    await tester.enterText(find.byKey(const Key('report-picker-search')), 'qqq');
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('report-picker-no-match')), findsOneWidget);
  });

  testWidgets('a child who opened nothing gets the empty state', (tester) async {
    await openDashboard(tester, reports: FakeReports());
    await tapKey(tester, 'dash-report-p3');
    expect(find.byKey(const Key('report-picker-empty')), findsOneWidget);
    expect(find.text('Nothing to report yet: this child has not opened a question.'), findsOneWidget);
    expect(find.byKey(const Key('report-picker-search')), findsNothing);
  });
}
