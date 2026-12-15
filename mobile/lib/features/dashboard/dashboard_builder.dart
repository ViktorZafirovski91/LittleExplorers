import '../learning/activity_models.dart';
import '../learning/library.dart';

/// Period of the parent dashboard (F05-R1). The choice lives in memory only.
enum DashboardPeriod {
  week(7),
  month(30),
  all(null);

  const DashboardPeriod(this.days);

  /// Length in days; null = no limit.
  final int? days;
}

/// A recent favourite: [locked] means premium text is not available on this device, so only the title is shown.
class DashboardFavorite {
  const DashboardFavorite({required this.questionId, required this.title, required this.language, required this.locked});
  final String questionId;
  final String title;
  final String language;
  final bool locked;
}

/// A completed quiz with the latest score ("x of y").
class DashboardQuiz {
  const DashboardQuiz({required this.questionId, required this.title, required this.correct, required this.total});
  final String questionId;
  final String title;
  final int correct;
  final int total;
}

class DashboardSummary {
  const DashboardSummary({
    required this.explored,
    required this.quizzes,
    required this.categories,
    required this.lastActivity,
    required this.hasActivity,
    required this.favorites,
    required this.recentQuizzes,
  });

  /// Questions meaningfully viewed in the period (same rule as the child's own progress screen).
  final int explored;

  /// Questions with a completed quiz in the period.
  final int quizzes;

  /// Distinct categories (from the release) of the explored questions.
  final int categories;

  /// Newest `lastOpenedAt` over all progress, regardless of the period; null when there is none.
  final DateTime? lastActivity;

  /// False = nothing happened in the period (drives the empty state).
  final bool hasActivity;
  final List<DashboardFavorite> favorites;
  final List<DashboardQuiz> recentQuizzes;
}

const dashboardListLimit = 5;

/// Pure aggregation for one child, no I/O (F05-R1, R2).
///
/// Question counts use the question's `lastOpenedAt`; quiz counts use the quiz's own `latestQuizAt` (exact: questions whose
/// newest quiz is in the period). Fallback for an older server without `latestQuizAt`: the question's `lastOpenedAt`.
/// An item without a usable date only counts in [DashboardPeriod.all]. The window is
/// inclusive: activity exactly `days` days before [now] still counts. [library] may be null (release not loaded yet):
/// then categories and titles are unavailable and counted as zero / skipped.
DashboardSummary buildDashboard({
  required Progress progress,
  required List<String> favoriteIds,
  required ContentLibrary? library,
  required DashboardPeriod period,
  required DateTime now,
}) {
  final days = period.days;
  final cutoff = days == null ? null : now.subtract(Duration(days: days));
  bool within(DateTime? at) => cutoff == null || (at != null && !at.isBefore(cutoff));
  bool inPeriod(QuestionProgress q) => within(q.lastOpenedAt);
  DateTime? quizAt(QuestionProgress q) => q.quiz?.latestQuizAt ?? q.lastOpenedAt;

  final active = progress.questions.where(inPeriod).toList();
  final categories = <String>{};
  var explored = 0;
  for (final q in active.where((q) => q.meaningfullyViewed)) {
    explored++;
    final item = library?.byId(q.questionId);
    if (item != null) categories.add(item.question.categoryId);
  }

  DateTime? lastActivity;
  for (final q in progress.questions) {
    for (final at in [q.lastOpenedAt, q.quiz?.latestQuizAt]) {
      if (at != null && (lastActivity == null || at.isAfter(lastActivity))) lastActivity = at;
    }
  }

  final withQuiz = progress.questions.where((q) => q.quiz != null && within(quizAt(q))).toList()
    ..sort((a, b) {
      final x = quizAt(a), y = quizAt(b);
      if (x == null || y == null) return x == null && y == null ? 0 : (x == null ? 1 : -1);
      return y.compareTo(x);
    });
  final recentQuizzes = <DashboardQuiz>[];
  for (final q in withQuiz) {
    final item = library?.byId(q.questionId);
    if (item == null) continue;
    recentQuizzes.add(DashboardQuiz(questionId: q.questionId, title: item.question.title, correct: q.quiz!.latestCorrect, total: q.quiz!.total));
    if (recentQuizzes.length == dashboardListLimit) break;
  }

  // Favourites arrive newest first and are not filtered by the period.
  final favorites = <DashboardFavorite>[];
  for (final id in favoriteIds) {
    final item = library?.byId(id);
    if (item == null) continue;
    favorites.add(DashboardFavorite(questionId: id, title: item.question.title, language: item.language, locked: !item.question.hasText));
    if (favorites.length == dashboardListLimit) break;
  }

  return DashboardSummary(
    explored: explored,
    quizzes: withQuiz.length,
    categories: categories.length,
    lastActivity: lastActivity,
    hasActivity: active.isNotEmpty || withQuiz.isNotEmpty,
    favorites: favorites,
    recentQuizzes: recentQuizzes,
  );
}
