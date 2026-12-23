import 'package:material_ui/material_ui.dart';

import '../../core/theme/characters.dart';
import '../../l10n/app_localizations.dart';
import '../../core/images/remote_image.dart';
import '../../core/theme/design_tokens.dart';
import '../../core/theme/kid_widgets.dart';
import '../accounts/ui_helpers.dart';
import 'activity_controller.dart';
import 'favorites_screen.dart';
import 'learning_controller.dart';
import 'library.dart';
import 'models.dart';
import 'progress_screen.dart';
import 'question_screen.dart';
import 'search_screen.dart';

/// Child home body: the categories (F04-R1, first part). Pull down to apply a newer release.
class CategoriesView extends StatefulWidget {
  const CategoriesView({super.key, required this.learning, required this.activity, required this.language, required this.ageBand});
  final LearningController learning;
  final ActivityController activity;
  final String language;
  final String ageBand;

  @override
  State<CategoriesView> createState() => _CategoriesViewState();
}

class _CategoriesViewState extends State<CategoriesView> {
  @override
  void initState() {
    super.initState();
    // Child mode is only reachable while a parent is signed in, so the entitled release may be tried.
    widget.learning.load(widget.language, signedIn: true);
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return ListenableBuilder(
      listenable: widget.learning,
      builder: (context, _) {
        final learning = widget.learning;
        final library = learning.library;
        if (learning.status == LearningStatus.loading || learning.status == LearningStatus.idle) {
          return const Center(child: CircularProgressIndicator());
        }
        if (library == null) {
          final offline = learning.status == LearningStatus.offline;
          return Center(
            child: Padding(
              padding: const EdgeInsets.all(24),
              child: Column(mainAxisSize: MainAxisSize.min, children: [
                Text(offline ? t.needsFirstLoad : t.loadFailed, textAlign: TextAlign.center, key: const Key('load-problem')),
                const SizedBox(height: 16),
                FilledButton(
                  key: const Key('load-retry'),
                  onPressed: () => learning.load(widget.language, signedIn: true, refresh: true),
                  child: Text(t.tryAgain),
                ),
              ]),
            ),
          );
        }
        final daily = library.dailyQuestion(learning.now());
        return RefreshIndicator(
          onRefresh: () async {
            await learning.load(widget.language, signedIn: true, refresh: true);
            if (learning.refreshFailed && context.mounted) {
              ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(t.loadFailed)));
            }
          },
          child: ListView(
            physics: const AlwaysScrollableScrollPhysics(),
            padding: const EdgeInsets.all(16),
            children: [
              if (daily != null) _DailyCard(item: daily, onTap: () => openQuestion(context, library, daily, widget.ageBand, widget.activity)),
              FilledButton.tonalIcon(
                key: const Key('open-search'),
                icon: const Icon(Icons.search),
                label: Align(alignment: AlignmentDirectional.centerStart, child: Text(t.searchHint)),
                onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(
                  builder: (_) => SearchScreen(library: library, activity: widget.activity, ageBand: widget.ageBand),
                )),
              ),
              const SizedBox(height: 12),
              Row(children: [
                Expanded(
                  child: FilledButton.tonalIcon(
                    key: const Key('open-favorites'),
                    icon: const Icon(Icons.favorite_border),
                    label: Text(t.favoritesTitle),
                    onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(
                      builder: (_) => FavoritesScreen(library: library, activity: widget.activity, ageBand: widget.ageBand),
                    )),
                  ),
                ),
                const SizedBox(width: 12),
                Expanded(
                  child: FilledButton.tonalIcon(
                    key: const Key('open-progress'),
                    icon: const Icon(Icons.emoji_nature_outlined),
                    label: Text(t.progressTitle),
                    onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(
                      builder: (_) => ProgressScreen(library: library, activity: widget.activity),
                    )),
                  ),
                ),
              ]),
              const SizedBox(height: 16),
              Text(t.exploreTitle, style: Theme.of(context).textTheme.titleLarge),
              const SizedBox(height: 12),
              TileGrid(children: [
                for (final (i, category) in library.categories.indexed)
                  _CategoryCard(
                    category: category,
                    color: Tokens.categoryAccent(i),
                    count: library.inCategory(category.id).length,
                    onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(
                      builder: (_) => QuestionListScreen(
                          learning: learning, activity: widget.activity, category: category, ageBand: widget.ageBand),
                    )),
                  ),
              ]),
            ],
          ),
        );
      },
    );
  }
}

/// F04-R1: the question of the day. Free questions only, the same for everyone on a date (ADR-0007 section 1).
class _DailyCard extends StatelessWidget {
  const _DailyCard({required this.item, required this.onTap});
  final LibraryQuestion item;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    return Padding(
      padding: const EdgeInsets.only(bottom: Tokens.space3),
      child: AccentTile(
        key: const Key('daily-question'),
        color: Tokens.sun,
        minHeight: Tokens.tapKidLarge,
        onTap: onTap,
        child: Row(children: [
          const Icon(Icons.wb_sunny_rounded, size: 40),
          const SizedBox(width: Tokens.space3),
          Expanded(
            child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
              Text(t.dailyTitle, style: theme.textTheme.labelLarge?.copyWith(color: Tokens.ink)),
              Text(item.question.title, style: theme.textTheme.titleMedium?.copyWith(color: Tokens.ink, fontWeight: FontWeight.w700)),
            ]),
          ),
          const Icon(Icons.chevron_right),
        ]),
      ),
    );
  }
}

class _CategoryCard extends StatelessWidget {
  const _CategoryCard({required this.category, required this.color, required this.count, required this.onTap});
  final Category category;
  final Color color;
  final int count;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    return AccentTile(
      key: Key('category-${category.id}'),
      color: color,
      onTap: onTap,
      child: Column(crossAxisAlignment: CrossAxisAlignment.start, mainAxisAlignment: MainAxisAlignment.end, children: [
        if (category.image != null) ...[
          RemoteImage(key: Key('category-image-${category.id}'), image: category.image!, color: Colors.white24, borderRadius: Tokens.radiusKid / 2),
          const SizedBox(height: Tokens.space2),
        ],
        Text(category.name, style: theme.textTheme.titleLarge?.copyWith(color: onAccent(color))),
        const SizedBox(height: Tokens.space1),
        Text(t.questionCount(count)),
      ]),
    );
  }
}

/// Questions of one category. Locked premium questions show their title only (F04-R9).
class QuestionListScreen extends StatelessWidget {
  const QuestionListScreen({super.key, required this.learning, required this.activity, required this.category, required this.ageBand});
  final LearningController learning;
  final ActivityController activity;
  final Category category;
  final String ageBand;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final library = learning.library!;
    final questions = library.inCategory(category.id);
    return Scaffold(
      appBar: AppBar(title: Text(category.name)),
      body: questions.isEmpty
          ? MascotEmptyState(message: t.noQuestionsInCategory)
          : ListView.builder(
              itemCount: questions.length,
              itemBuilder: (context, i) => QuestionTile(
                item: questions[i],
                onOpen: () => openQuestion(context, library, questions[i], ageBand, activity),
              ),
            ),
    );
  }
}

/// One row in a question list; also used for related questions.
class QuestionTile extends StatelessWidget {
  const QuestionTile({super.key, required this.item, required this.onOpen, this.action});
  final LibraryQuestion item;
  final VoidCallback onOpen;

  /// Optional extra button before the chevron or lock (the favourites list uses it to remove an item).
  final Widget? action;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final locked = !item.question.hasText;
    return Semantics(
      label: locked ? t.lockedSemantics(item.question.title) : null,
      button: locked,
      onTap: locked ? () => showLockedPrompt(context) : null,
      excludeSemantics: locked,
      child: ListTile(
        key: Key('question-${item.question.id}'),
        title: Text(item.question.title),
        subtitle: item.isFallback ? Text(languageName(t, item.language)) : null,
        trailing: action == null
            ? Icon(locked ? Icons.lock_outline : Icons.chevron_right)
            : Row(mainAxisSize: MainAxisSize.min, children: [action!, Icon(locked ? Icons.lock_outline : Icons.chevron_right)]),
        onTap: locked ? () => showLockedPrompt(context) : onOpen,
      ),
    );
  }
}

/// Placeholder paywall prompt (F04-R9): parent-facing, and deliberately no purchase action; payments are not built (F06).
Future<void> showLockedPrompt(BuildContext context) {
  final t = AppLocalizations.of(context)!;
  return showDialog<void>(
    context: context,
    builder: (_) => AlertDialog(
      key: const Key('locked-prompt'),
      title: Text(t.lockedDialogTitle),
      content: Text(t.lockedDialogBody),
      actions: [TextButton(onPressed: () => Navigator.of(context).pop(), child: Text(t.closeLabel))],
    ),
  );
}
