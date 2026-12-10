import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import 'activity_controller.dart';
import 'activity_models.dart';
import 'library.dart';

/// The child's own progress (F04-R7): what they explored, the quizzes they finished and their scores. Deliberately gentle:
/// no pass or fail, no streaks, no rewards (ADR-0007 open question 6, recommended answer).
class ProgressScreen extends StatefulWidget {
  const ProgressScreen({super.key, required this.library, required this.activity});
  final ContentLibrary library;
  final ActivityController activity;

  @override
  State<ProgressScreen> createState() => _ProgressScreenState();
}

class _ProgressScreenState extends State<ProgressScreen> {
  @override
  void initState() {
    super.initState();
    widget.activity.loadProgress();
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.progressTitle)),
      body: ListenableBuilder(
        listenable: widget.activity,
        builder: (context, _) {
          final activity = widget.activity;
          final progress = activity.progress;
          if (progress == null) {
            if (activity.progressState == LoadState.failed) {
              return Center(
                child: Padding(
                  padding: const EdgeInsets.all(24),
                  child: Column(mainAxisSize: MainAxisSize.min, children: [
                    Text(t.progressLoadFailed, textAlign: TextAlign.center, key: const Key('progress-problem')),
                    const SizedBox(height: 16),
                    FilledButton(key: const Key('progress-retry'), onPressed: activity.loadProgress, child: Text(t.tryAgain)),
                  ]),
                ),
              );
            }
            return const Center(child: CircularProgressIndicator());
          }
          return _content(context, t, progress);
        },
      ),
    );
  }

  Widget _content(BuildContext context, AppLocalizations t, Progress progress) {
    final theme = Theme.of(context);
    final library = widget.library;
    // Categories are derived on the device from the release (the server does not serve them yet).
    final viewedByCategory = <String, int>{};
    for (final q in progress.questions.where((q) => q.meaningfullyViewed)) {
      final item = library.byId(q.questionId);
      if (item != null) viewedByCategory.update(item.question.categoryId, (n) => n + 1, ifAbsent: () => 1);
    }
    final quizzes = [
      for (final q in progress.questions)
        if (q.quiz != null && library.byId(q.questionId) != null) (library.byId(q.questionId)!, q.quiz!),
    ];
    if (progress.totals.questionsOpened == 0 && quizzes.isEmpty) {
      return Center(
        child: Padding(
          padding: const EdgeInsets.all(24),
          child: Text(t.progressEmpty, textAlign: TextAlign.center, key: const Key('progress-empty')),
        ),
      );
    }
    return RefreshIndicator(
      onRefresh: widget.activity.loadProgress,
      child: ListView(physics: const AlwaysScrollableScrollPhysics(), padding: const EdgeInsets.all(16), children: [
        Wrap(spacing: 12, runSpacing: 12, children: [
          _Stat(const Key('stat-explored'), t.progressExplored, progress.totals.questionsMeaningfullyViewed),
          _Stat(const Key('stat-quizzes'), t.progressQuizzes, progress.totals.quizzesCompleted),
          _Stat(const Key('stat-categories'), t.progressCategories, viewedByCategory.length),
          _Stat(const Key('stat-favorites'), t.progressFavorites, progress.totals.favorites),
        ]),
        const SizedBox(height: 24),
        Text(t.progressByCategory, style: theme.textTheme.titleMedium),
        const SizedBox(height: 8),
        for (final category in library.categories)
          _CategoryRow(
            key: Key('progress-category-${category.id}'),
            name: category.name,
            done: viewedByCategory[category.id] ?? 0,
            total: library.inCategory(category.id).length,
          ),
        if (quizzes.isNotEmpty) ...[
          const SizedBox(height: 24),
          Text(t.progressQuizSection, style: theme.textTheme.titleMedium),
          for (final (item, score) in quizzes)
            ListTile(
              key: Key('quiz-score-${item.question.id}'),
              contentPadding: EdgeInsets.zero,
              title: Text(item.question.title),
              subtitle: Text(t.quizBestLast(score.bestCorrect, score.latestCorrect, score.total)),
            ),
        ],
      ]),
    );
  }
}

class _Stat extends StatelessWidget {
  const _Stat(Key key, this.label, this.value) : super(key: key);
  final String label;
  final int value;

  @override
  Widget build(BuildContext context) {
    final theme = Theme.of(context);
    return Semantics(
      label: '$label: $value',
      excludeSemantics: true,
      child: SizedBox(
        width: 150,
        child: Card(
          child: Padding(
            padding: const EdgeInsets.all(12),
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text('$value', style: theme.textTheme.headlineMedium),
              Text(label),
            ]),
          ),
        ),
      ),
    );
  }
}

class _CategoryRow extends StatelessWidget {
  const _CategoryRow({super.key, required this.name, required this.done, required this.total});
  final String name;
  final int done;
  final int total;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Padding(
      padding: const EdgeInsets.symmetric(vertical: 6),
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          Expanded(child: Text(name)),
          Text(t.categoryProgress(done, total)),
        ]),
        const SizedBox(height: 4),
        LinearProgressIndicator(value: total == 0 ? 0 : (done / total).clamp(0, 1).toDouble()),
      ]),
    );
  }
}
