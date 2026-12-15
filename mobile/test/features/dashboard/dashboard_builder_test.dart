import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/dashboard/dashboard_builder.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/library.dart';

import '../../support/content_fixtures.dart';

/// F05 mobile slice M1: pure aggregation (R1, R2). No widgets, no I/O.
final now = DateTime.utc(2026, 12, 10, 12);

final categories = [
  {'id': 'c1', 'slug': 'space', 'name': 'Space'},
  {'id': 'c2', 'slug': 'earth', 'name': 'Earth'},
];

ContentLibrary library() => ContentLibrary('en', {
      'en': releaseOf(
        'en',
        1,
        [
          questionJson('q1'),
          questionJson('q2', category: 'c2'),
          questionJson('q3'),
          questionJson('q-locked', free: false, locked: true),
        ],
        categories: categories,
      ),
    });

QuestionProgress viewed(String id, DateTime? last, {QuizScore? quiz}) =>
    QuestionProgress(questionId: id, openCount: 1, meaningfullyViewedAt: last, lastOpenedAt: last, quiz: quiz);

const score = QuizScore(attempts: 2, total: 3, bestCorrect: 3, latestCorrect: 2);

DashboardSummary build(Progress progress, DashboardPeriod period, {List<String> favorites = const [], ContentLibrary? lib, bool noLibrary = false}) =>
    buildDashboard(progress: progress, favoriteIds: favorites, library: noLibrary ? null : (lib ?? library()), period: period, now: now);

void main() {
  final seeded = Progress(questions: [
    viewed('q1', now.subtract(const Duration(days: 2)), quiz: score),
    viewed('q2', now.subtract(const Duration(days: 10))),
    QuestionProgress(questionId: 'q3', openCount: 1, lastOpenedAt: now.subtract(const Duration(days: 40))), // opened, not meaningful
    QuestionProgress(questionId: 'q-locked', openCount: 1, meaningfullyViewedAt: now), // viewed, but no lastOpenedAt
  ]);

  test('numbers match the seeded progress for 7, 30 days and all time', () {
    final week = build(seeded, DashboardPeriod.week);
    expect((week.explored, week.quizzes, week.categories), (1, 1, 1));

    final month = build(seeded, DashboardPeriod.month);
    expect((month.explored, month.quizzes, month.categories), (2, 1, 2));

    final all = build(seeded, DashboardPeriod.all);
    expect((all.explored, all.quizzes, all.categories), (3, 1, 2)); // q1, q2 and the undated locked one; q3 not meaningful
  });

  test('last activity is the newest lastOpenedAt over all progress, independent of the period', () {
    final week = build(seeded, DashboardPeriod.week);
    final month = build(seeded, DashboardPeriod.month);
    expect(week.lastActivity, now.subtract(const Duration(days: 2)));
    expect(month.lastActivity, week.lastActivity);
  });

  test('period boundary is inclusive: exactly 7 days counts, one second earlier does not', () {
    final edge = Progress(questions: [
      viewed('q1', now.subtract(const Duration(days: 7))),
      viewed('q2', now.subtract(const Duration(days: 7, seconds: 1))),
    ]);
    expect(build(edge, DashboardPeriod.week).explored, 1);
    expect(build(edge, DashboardPeriod.month).explored, 2);

    final monthEdge = Progress(questions: [
      viewed('q1', now.subtract(const Duration(days: 30))),
      viewed('q2', now.subtract(const Duration(days: 30, seconds: 1))),
    ]);
    expect(build(monthEdge, DashboardPeriod.month).explored, 1);
    expect(build(monthEdge, DashboardPeriod.all).explored, 2);
  });

  test('empty progress gives zeros, no activity date and the empty flag', () {
    for (final period in DashboardPeriod.values) {
      final s = build(const Progress(), period);
      expect((s.explored, s.quizzes, s.categories, s.hasActivity, s.lastActivity), (0, 0, 0, false, null));
      expect(s.favorites, isEmpty);
      expect(s.recentQuizzes, isEmpty);
    }
  });

  test('activity only outside the period is empty for that period but keeps the last activity date', () {
    final old = Progress(questions: [viewed('q1', now.subtract(const Duration(days: 60)))]);
    final week = build(old, DashboardPeriod.week);
    expect(week.hasActivity, isFalse);
    expect(week.lastActivity, now.subtract(const Duration(days: 60)));
    expect(build(old, DashboardPeriod.all).hasActivity, isTrue);
  });

  test('recent quizzes: newest first, "x of y" from the latest attempt, only inside the period', () {
    final p = Progress(questions: [
      viewed('q1', now.subtract(const Duration(days: 3)), quiz: score),
      viewed('q2', now.subtract(const Duration(days: 1)), quiz: const QuizScore(attempts: 1, total: 4, bestCorrect: 4, latestCorrect: 4)),
      viewed('q3', now.subtract(const Duration(days: 20)), quiz: score),
    ]);
    final week = build(p, DashboardPeriod.week);
    expect([for (final q in week.recentQuizzes) q.questionId], ['q2', 'q1']);
    expect((week.recentQuizzes.first.correct, week.recentQuizzes.first.total), (4, 4));
    expect((week.recentQuizzes.last.correct, week.recentQuizzes.last.total), (2, 3));
    expect(week.quizzes, 2);
    expect(build(p, DashboardPeriod.month).quizzes, 3);
  });

  test('quiz counts use latestQuizAt, not the question last-opened date', () {
    final p = Progress(questions: [
      // opened 2 days ago, but the quiz was taken 20 days ago: not in the week
      viewed('q1', now.subtract(const Duration(days: 2)),
          quiz: QuizScore(attempts: 2, total: 3, bestCorrect: 3, latestCorrect: 2, latestQuizAt: now.subtract(const Duration(days: 20)))),
      // opened 20 days ago, quiz 1 day ago: in the week although the question is not
      viewed('q2', now.subtract(const Duration(days: 20)),
          quiz: QuizScore(attempts: 1, total: 4, bestCorrect: 4, latestCorrect: 4, latestQuizAt: now.subtract(const Duration(days: 1)))),
    ]);
    final week = build(p, DashboardPeriod.week);
    expect(week.quizzes, 1);
    expect([for (final q in week.recentQuizzes) q.questionId], ['q2']);
    expect(build(p, DashboardPeriod.month).quizzes, 2);
    expect([for (final q in build(p, DashboardPeriod.month).recentQuizzes) q.questionId], ['q2', 'q1']); // by quiz time
    expect(build(p, DashboardPeriod.week).hasActivity, isTrue);
  });

  test('quiz period boundary on latestQuizAt is inclusive', () {
    QuestionProgress at(String id, Duration ago) => viewed(id, null,
        quiz: QuizScore(attempts: 1, total: 3, bestCorrect: 3, latestCorrect: 3, latestQuizAt: now.subtract(ago)));
    expect(build(Progress(questions: [at('q1', const Duration(days: 7))]), DashboardPeriod.week).quizzes, 1);
    expect(build(Progress(questions: [at('q1', const Duration(days: 7, seconds: 1))]), DashboardPeriod.week).quizzes, 0);
  });

  test('an older server without latestQuizAt falls back to the last-opened date', () {
    final p = Progress(questions: [viewed('q1', now.subtract(const Duration(days: 3)), quiz: score)]);
    expect(build(p, DashboardPeriod.week).quizzes, 1);
  });

  group('lastActivity considers quizzes', () {
    QuizScore quizAt(Duration ago) =>
        QuizScore(attempts: 1, total: 3, bestCorrect: 3, latestCorrect: 3, latestQuizAt: now.subtract(ago));

    test('a quiz newer than any open wins', () {
      final p = Progress(questions: [viewed('q1', now.subtract(const Duration(days: 5)), quiz: quizAt(const Duration(days: 1)))]);
      expect(build(p, DashboardPeriod.week).lastActivity, now.subtract(const Duration(days: 1)));
    });

    test('an older quiz leaves the last open unchanged', () {
      final p = Progress(questions: [viewed('q1', now.subtract(const Duration(days: 2)), quiz: quizAt(const Duration(days: 6)))]);
      expect(build(p, DashboardPeriod.week).lastActivity, now.subtract(const Duration(days: 2)));
    });

    test('no quiz or no latestQuizAt leaves the last open unchanged', () {
      final p = Progress(questions: [
        viewed('q1', now.subtract(const Duration(days: 3)), quiz: score),
        viewed('q2', now.subtract(const Duration(days: 4))),
      ]);
      expect(build(p, DashboardPeriod.week).lastActivity, now.subtract(const Duration(days: 3)));
    });

    test('a quiz outside the period still counts and null when nothing', () {
      final p = Progress(questions: [viewed('q1', null, quiz: quizAt(const Duration(days: 50)))]);
      expect(build(p, DashboardPeriod.week).lastActivity, now.subtract(const Duration(days: 50)));
      expect(build(const Progress(), DashboardPeriod.week).lastActivity, isNull);
    });
  });

  test('favourites keep their order, show titles, mark locked premium, skip unknown ids and ignore the period', () {
    final s = build(const Progress(), DashboardPeriod.week, favorites: ['q-locked', 'unknown', 'q1']);
    expect([for (final f in s.favorites) f.questionId], ['q-locked', 'q1']);
    expect(s.favorites.first.locked, isTrue);
    expect(s.favorites.first.title, 'Title q-locked'); // title only
    expect(s.favorites.last.locked, isFalse);
    expect(s.favorites.last.language, 'en');
  });

  test('lists are capped at $dashboardListLimit', () {
    final ids = [for (var i = 0; i < 8; i++) 'x$i'];
    final lib = ContentLibrary('en', {'en': releaseOf('en', 1, [for (final id in ids) questionJson(id)])});
    final p = Progress(questions: [for (final id in ids) viewed(id, now, quiz: score)]);
    final s = build(p, DashboardPeriod.all, favorites: ids, lib: lib);
    expect(s.favorites.length, dashboardListLimit);
    expect(s.recentQuizzes.length, dashboardListLimit);
    expect(s.quizzes, 8); // the count is not capped
  });

  test('without a loaded library counts still work and titles and categories are skipped', () {
    final s = build(seeded, DashboardPeriod.month, favorites: ['q1'], noLibrary: true);
    expect((s.explored, s.quizzes, s.categories), (2, 1, 0));
    expect(s.favorites, isEmpty);
    expect(s.recentQuizzes, isEmpty);
  });
}
