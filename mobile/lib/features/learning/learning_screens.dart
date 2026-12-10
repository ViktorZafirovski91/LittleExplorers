import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../accounts/ui_helpers.dart';
import 'learning_controller.dart';
import 'library.dart';
import 'models.dart';
import 'question_screen.dart';

/// Child home body: the categories (F04-R1, first part). Pull down to apply a newer release.
class CategoriesView extends StatefulWidget {
  const CategoriesView({super.key, required this.learning, required this.language, required this.ageBand});
  final LearningController learning;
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
              Text(t.exploreTitle, style: Theme.of(context).textTheme.titleLarge),
              const SizedBox(height: 12),
              for (final category in library.categories)
                _CategoryCard(
                  category: category,
                  count: library.inCategory(category.id).length,
                  onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(
                    builder: (_) => QuestionListScreen(
                        learning: learning, category: category, ageBand: widget.ageBand),
                  )),
                ),
            ],
          ),
        );
      },
    );
  }
}

class _CategoryCard extends StatelessWidget {
  const _CategoryCard({required this.category, required this.count, required this.onTap});
  final Category category;
  final int count;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Card(
      child: ListTile(
        key: Key('category-${category.id}'),
        title: Text(category.name, style: Theme.of(context).textTheme.titleMedium),
        subtitle: Text(t.questionCount(count)),
        trailing: const Icon(Icons.chevron_right),
        onTap: onTap,
      ),
    );
  }
}

/// Questions of one category. Locked premium questions show their title only (F04-R9).
class QuestionListScreen extends StatelessWidget {
  const QuestionListScreen({super.key, required this.learning, required this.category, required this.ageBand});
  final LearningController learning;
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
          ? Center(child: Text(t.noQuestionsInCategory))
          : ListView.builder(
              itemCount: questions.length,
              itemBuilder: (context, i) => QuestionTile(
                item: questions[i],
                onOpen: () => openQuestion(context, library, questions[i], ageBand),
              ),
            ),
    );
  }
}

/// One row in a question list; also used for related questions.
class QuestionTile extends StatelessWidget {
  const QuestionTile({super.key, required this.item, required this.onOpen});
  final LibraryQuestion item;
  final VoidCallback onOpen;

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
        trailing: Icon(locked ? Icons.lock_outline : Icons.chevron_right),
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
