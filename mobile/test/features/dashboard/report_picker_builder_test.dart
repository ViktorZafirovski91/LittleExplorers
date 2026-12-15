import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/dashboard/report_picker_builder.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/library.dart';

import '../../support/content_fixtures.dart';

/// F05-R5: which questions a parent can report for a child (pure logic, no widgets).
final t0 = DateTime.utc(2026, 12, 10, 12);
QuestionProgress opened(String id, {int days = 0, int count = 1, bool dated = true}) =>
    QuestionProgress(questionId: id, openCount: count, lastOpenedAt: dated ? t0.subtract(Duration(days: days)) : null);

ContentLibrary enLibrary(List<Map<String, dynamic>> questions) => ContentLibrary('en', {'en': releaseOf('en', 1, questions)});

List<String> ids(List<ReportableQuestion> l) => [for (final q in l) q.questionId];

void main() {
  group('reportableQuestions', () {
    test('newest first; unknown date after dated ones; ties by id', () {
      final library = enLibrary([for (final id in ['a', 'b', 'c', 'd']) questionJson(id)]);
      final result = reportableQuestions(
        progress: Progress(questions: [opened('b', days: 5), opened('d', dated: false), opened('a', days: 1), opened('c', days: 5)]),
        library: library,
        learningLocale: 'en',
      );
      expect(ids(result), ['a', 'b', 'c', 'd']);
    });

    test('leaves out never-opened, locked premium and questions missing from the release', () {
      final library = enLibrary([questionJson('ok'), questionJson('never'), questionJson('locked', free: false, locked: true)]);
      final result = reportableQuestions(
        progress: Progress(questions: [
          opened('ok'),
          const QuestionProgress(questionId: 'never', openCount: 0),
          opened('locked'),
          opened('archived-or-unknown'),
        ]),
        library: library,
        learningLocale: 'en',
      );
      expect(ids(result), ['ok']);
    });

    test('a question listed twice in progress appears once', () {
      final library = enLibrary([questionJson('a')]);
      final result = reportableQuestions(progress: Progress(questions: [opened('a'), opened('a', days: 3)]), library: library, learningLocale: 'en');
      expect(ids(result), ['a']);
    });

    test('title and locale are the learning language, else the language the release served', () {
      final library = ContentLibrary('en', {
        'en': releaseOf('en', 1, [questionJson('both'), questionJson('only-en')]),
        'mk': releaseOf('mk', 1, [questionJson('both', suffix: ' MK'), questionJson('only-mk', suffix: ' MK')]),
      });
      final result = reportableQuestions(
        progress: Progress(questions: [opened('both'), opened('only-en', days: 1), opened('only-mk', days: 2)]),
        library: library,
        learningLocale: 'mk',
      );
      final byId = {for (final q in result) q.questionId: q};
      expect((byId['both']!.locale, byId['both']!.title), ('mk', 'Title both MK'));
      expect(byId['only-en']!.locale, 'en'); // F03 fallback: the language actually served
      expect(byId['only-mk']!.locale, 'mk');
    });

    test('no progress gives an empty list', () {
      expect(reportableQuestions(progress: const Progress(), library: enLibrary([questionJson('a')]), learningLocale: 'en'), isEmpty);
    });
  });

  group('filterReportable', () {
    final library = ContentLibrary('mk', {
      'mk': releaseOf('mk', 1, [
        for (var i = 0; i < 60; i++) questionJson('q$i', title: 'Прашање број $i'),
        questionJson('sky', title: 'Зошто небото е сино?'),
      ]),
    });
    final all = reportableQuestions(
      progress: Progress(questions: [for (var i = 0; i < 60; i++) opened('q$i', days: i), opened('sky', days: 100)]),
      library: library,
      learningLocale: 'mk',
    );

    test('without a query only the 50 most recent are shown', () {
      expect(all.length, 61);
      final shown = filterReportable(all, '  ');
      expect(shown.length, reportPickerRecentLimit);
      expect(shown.first.questionId, 'q0');
      expect(ids(shown), isNot(contains('sky')));
    });

    test('a query reaches older questions beyond the 50, Latin spelling finds Cyrillic titles', () {
      expect(ids(filterReportable(all, 'zosto')), ['sky']);
      expect(ids(filterReportable(all, 'ЗОШ нeбо')), ['sky']);
    });

    test('every word must match; no match gives an empty list', () {
      expect(filterReportable(all, 'zosto xyz'), isEmpty);
    });
  });
}
