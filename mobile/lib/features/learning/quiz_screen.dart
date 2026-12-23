import 'package:material_ui/material_ui.dart';

import '../../core/theme/design_tokens.dart';
import '../../core/theme/kid_widgets.dart';
import '../../l10n/app_localizations.dart';
import 'activity_controller.dart';
import 'library.dart';
import 'models.dart';

/// Quiz for one question (F04-R5). Multiple choice and true/false, one item at a time, instant feedback, and no pass or fail:
/// the end shows "x of y" and the child may retake as often as they like. Feedback is computed here from the release.
class QuizScreen extends StatefulWidget {
  const QuizScreen({super.key, required this.item, required this.activity, required this.layerCount});
  final LibraryQuestion item;

  /// Layers the profile's band shows (ADR-0011): only items up to this layer are asked and counted.
  final int layerCount;
  final ActivityController activity;

  @override
  State<QuizScreen> createState() => _QuizScreenState();
}

class _QuizScreenState extends State<QuizScreen> {
  late final List<QuizItem> _items = [for (final i in widget.item.question.quiz) if (i.layer <= widget.layerCount) i];
  int _index = 0;
  int _correct = 0;
  int? _chosen; // option picked for the current item; locks the item and shows feedback
  bool _finished = false;

  @override
  void initState() {
    super.initState();
    widget.activity.recordQuizStarted(widget.item.question.id, widget.item.language);
  }

  void _choose(int option) {
    if (_chosen != null) return;
    setState(() {
      _chosen = option;
      if (option == _items[_index].correctIndex) _correct++;
    });
  }

  void _next() {
    if (_index + 1 < _items.length) {
      setState(() {
        _index++;
        _chosen = null;
      });
      return;
    }
    setState(() => _finished = true);
    // Every completed run is recorded, retakes included.
    widget.activity.recordQuizCompleted(widget.item.question.id, widget.item.language, correct: _correct, total: _items.length);
  }

  void _retake() => setState(() {
        _index = 0;
        _correct = 0;
        _chosen = null;
        _finished = false;
      });

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.quizTitle)),
      body: _finished ? _result(t) : _itemView(t),
    );
  }

  Widget _itemView(AppLocalizations t) {
    final theme = Theme.of(context);
    final item = _items[_index];
    final chosen = _chosen;
    final last = _index + 1 == _items.length;
    return ListView(padding: const EdgeInsets.all(16), children: [
      Text(t.quizProgress(_index + 1, _items.length), key: const Key('quiz-progress'), style: theme.textTheme.labelLarge),
      const SizedBox(height: 8),
      Text(item.prompt, key: const Key('quiz-prompt'), style: theme.textTheme.titleLarge),
      const SizedBox(height: 16),
      for (var i = 0; i < item.options.length; i++) _option(item, i, chosen),
      if (chosen != null) ...[
        const SizedBox(height: 8),
        Semantics(
          liveRegion: true,
          child: Text(
            chosen == item.correctIndex ? t.quizCorrect : t.quizWrong(item.options[item.correctIndex]),
            key: const Key('quiz-feedback'),
            style: theme.textTheme.titleMedium,
          ),
        ),
        const SizedBox(height: 16),
        FilledButton(key: const Key('quiz-next'), onPressed: _next, child: Text(last ? t.quizFinish : t.quizNext)),
      ],
    ]);
  }

  Widget _option(QuizItem item, int i, int? chosen) {
    final isCorrect = i == item.correctIndex;
    final picked = chosen == i;
    final scheme = Theme.of(context).colorScheme;
    // After answering, show the right answer and the child's pick; wrong picks are marked gently, no red alarm.
    // Never colour alone: the right answer gets a check, a wrong pick gets an outline icon.
    final icon = chosen == null
        ? null
        : isCorrect
            ? const Icon(Icons.check_circle_rounded, color: Tokens.leaf)
            : picked
                ? const Icon(Icons.cancel_outlined)
                : null;
    final highlighted = chosen != null && (picked || isCorrect);
    return Padding(
      padding: const EdgeInsets.only(bottom: Tokens.space3),
      child: OutlinedButton(
        key: Key('quiz-option-$i'),
        style: OutlinedButton.styleFrom(
          alignment: AlignmentDirectional.centerStart,
          minimumSize: const Size.fromHeight(Tokens.tapKidLarge),
          padding: const EdgeInsets.symmetric(horizontal: Tokens.space4, vertical: Tokens.space3),
          disabledForegroundColor: Tokens.ink, // answered items are disabled but must stay readable
          backgroundColor: highlighted ? (isCorrect ? Tokens.leaf.withValues(alpha: 0.12) : Tokens.creamDeep) : Colors.white,
          side: BorderSide(width: highlighted ? 4 : 2, color: highlighted && isCorrect ? Tokens.leaf : scheme.primary),
        ),
        onPressed: chosen == null ? () => _choose(i) : null,
        child: Row(children: [Expanded(child: Text(item.options[i])), ?icon]),
      ),
    );
  }

  Widget _result(AppLocalizations t) {
    final theme = Theme.of(context);
    return ListView(padding: const EdgeInsets.all(24), children: [
      StarRow(earned: _correct, total: _items.length),
      const SizedBox(height: 16),
      Text(t.quizResult(_correct, _items.length), key: const Key('quiz-result'), style: theme.textTheme.headlineMedium, textAlign: TextAlign.center),
      const SizedBox(height: 8),
      Text(t.quizResultNote, textAlign: TextAlign.center),
      const SizedBox(height: 24),
      FilledButton(key: const Key('quiz-retake'), onPressed: _retake, child: Text(t.quizTryAgain)),
      const SizedBox(height: 8),
      OutlinedButton(key: const Key('quiz-back'), onPressed: () => Navigator.of(context).pop(), child: Text(t.quizBack)),
    ]);
  }
}
