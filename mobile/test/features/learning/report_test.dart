import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/question_screen.dart';
import 'package:little_explorers/features/learning/report_repository.dart';
import 'package:little_explorers/l10n/app_localizations.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';

const q1 = '11111111-1111-4111-8111-111111111111';

class FakeReportRepository implements ReportRepository {
  FakeReportRepository([this.outcome = ReportOutcome.sent]);
  ReportOutcome outcome;
  final sent = <(String, String, ReportReason)>[];

  @override
  Future<ReportOutcome> submit(String questionId, String locale, ReportReason reason) async {
    sent.add((questionId, locale, reason));
    return outcome;
  }
}

Future<void> openScreen(WidgetTester tester, {FakeReportRepository? reports, Locale locale = const Locale('en')}) async {
  final release = releaseOf('mk', 1, [questionJson(q1, suffix: ' MK')]);
  final library = ContentLibrary('mk', {'mk': release});
  await tester.pumpWidget(MaterialApp(
    locale: locale,
    localizationsDelegates: [AppLocalizations.delegate, ...GlobalMaterialLocalizations.delegates],
    supportedLocales: AppLocalizations.supportedLocales,
    home: QuestionScreen(
      library: library,
      item: library.byId(q1)!,
      ageBand: '5-7',
      activity: ActivityController(FakeLearningRepository(), reports: reports),
    ),
  ));
  await tester.pumpAndSettle();
}

void main() {
  group('ApiReportRepository (F02-R8)', () {
    Future<(ReportOutcome, List<http.Request>)> run(Future<http.Response> Function(http.Request) handler) async {
      final seen = <http.Request>[];
      final mock = MockClient((r) async {
        seen.add(r);
        return handler(r);
      });
      final api = ApiClient(baseUrl: 'http://test', tokens: MemoryTokenStore(), client: mock);
      return (await ApiReportRepository(api).submit(q1, 'mk', ReportReason.typoTranslation), seen);
    }

    test('posts only reasonCode and locale to the question reports URL', () async {
      final (outcome, seen) = await run((_) async => http.Response('', 202));
      expect(outcome, ReportOutcome.sent);
      expect(seen.single.method, 'POST');
      expect(seen.single.url.toString(), 'http://test/api/v1/content/questions/$q1/reports');
      expect(jsonDecode(seen.single.body), {'reasonCode': 'typo_translation', 'locale': 'mk'});
    });

    test('maps 404, 429, other failures and network errors', () async {
      expect((await run((_) async => http.Response('', 404))).$1, ReportOutcome.notFound);
      expect((await run((_) async => http.Response('', 429))).$1, ReportOutcome.rateLimited);
      expect((await run((_) async => http.Response('', 400))).$1, ReportOutcome.failed);
      expect((await run((_) async => http.Response('', 413))).$1, ReportOutcome.failed);
      expect((await run((_) async => throw const SocketException('offline'))).$1, ReportOutcome.failed);
      expect((await run((_) async => throw http.ClientException('offline'))).$1, ReportOutcome.failed);
    });

    test('reason codes match ADR-0005', () {
      expect([for (final r in ReportReason.values) r.code], ['wrong_fact', 'unclear', 'typo_translation', 'quiz_wrong', 'inappropriate', 'other']);
    });
  });

  group('report button', () {
    testWidgets('picker lists the six reasons; choosing one sends it and confirms', (tester) async {
      final reports = FakeReportRepository();
      await openScreen(tester, reports: reports);
      await tester.ensureVisible(find.byKey(const Key('report-problem')));
      await tester.tap(find.byKey(const Key('report-problem')));
      await tester.pumpAndSettle();

      expect(find.byKey(const Key('report-dialog')), findsOneWidget);
      expect(find.byType(SimpleDialogOption), findsNWidgets(6));
      expect(find.byType(TextField), findsNothing); // no free text
      await tester.tap(find.byKey(const Key('report-reason-quiz_wrong')));
      await tester.pumpAndSettle();

      expect(reports.sent, [(q1, 'mk', ReportReason.quizWrong)]);
      expect(find.text('Thank you! We will have a look.'), findsOneWidget);
    });

    testWidgets('rate limit and failures show a message; closing the picker sends nothing', (tester) async {
      final reports = FakeReportRepository(ReportOutcome.rateLimited);
      await openScreen(tester, reports: reports);
      await tester.ensureVisible(find.byKey(const Key('report-problem')));
      await tester.tap(find.byKey(const Key('report-problem')));
      await tester.pumpAndSettle();
      await tester.tapAt(const Offset(2, 2)); // dismiss the dialog
      await tester.pumpAndSettle();
      expect(reports.sent, isEmpty);

      await tester.tap(find.byKey(const Key('report-problem')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('report-reason-other')));
      await tester.pumpAndSettle();
      expect(find.text('You have sent a lot of reports. Please try again later.'), findsOneWidget);

      reports.outcome = ReportOutcome.notFound;
      await tester.pump(const Duration(seconds: 5));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('report-problem')));
      await tester.pumpAndSettle();
      await tester.tap(find.byKey(const Key('report-reason-other')));
      await tester.pumpAndSettle();
      expect(find.text("That didn't work. Check your internet and try again."), findsOneWidget);
    });

    testWidgets('labels are localised in Macedonian', (tester) async {
      await openScreen(tester, reports: FakeReportRepository(), locale: const Locale('mk'));
      expect(find.text('Пријави проблем'), findsOneWidget);
    });

    testWidgets('no button without a report repository', (tester) async {
      await openScreen(tester);
      expect(find.byKey(const Key('report-problem')), findsNothing);
    });
  });
}
