import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../accounts/models.dart';
import '../accounts/ui_helpers.dart';
import '../language/language_ui.dart';
import 'learning_screens.dart';
import 'library.dart';

void openQuestion(BuildContext context, ContentLibrary library, LibraryQuestion item, String ageBand) {
  Navigator.of(context).push(MaterialPageRoute<void>(
    builder: (_) => QuestionScreen(library: library, item: item, ageBand: ageBand),
  ));
}

/// One question: short answer and the three explanation levels (F04-R2), fallback label (F03-R6), related questions (F04-R4).
class QuestionScreen extends StatefulWidget {
  const QuestionScreen({super.key, required this.library, required this.item, required this.ageBand});
  final ContentLibrary library;
  final LibraryQuestion item;

  /// The active profile's age band; picks the level shown first.
  final String ageBand;

  @override
  State<QuestionScreen> createState() => _QuestionScreenState();
}

class _QuestionScreenState extends State<QuestionScreen> {
  // Kept in memory for this view only (ADR-0007: "remembered per question view").
  late String _band = defaultBand(widget.ageBand);

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final question = widget.item.question;
    final levels = question.levels!; // locked questions never open this screen
    final related = widget.library.related(question.id);
    return Scaffold(
      appBar: AppBar(title: Text(question.title)),
      body: ListView(padding: const EdgeInsets.all(16), children: [
        Text(question.title, style: theme.textTheme.headlineSmall),
        if (widget.item.isFallback) ...[
          const SizedBox(height: 8),
          Row(key: const Key('fallback-label'), children: [
            const NotInYourLanguageLabel(),
            const SizedBox(width: 8),
            Expanded(child: Text(t.fallbackLabel(languageName(t, widget.item.language)))),
          ]),
        ],
        if ((question.shortAnswer ?? '').isNotEmpty) ...[
          const SizedBox(height: 12),
          Text(question.shortAnswer!, key: const Key('short-answer'), style: theme.textTheme.titleMedium),
        ],
        const SizedBox(height: 16),
        Semantics(
          label: t.levelPickerLabel,
          child: SegmentedButton<String>(
            key: const Key('level-picker'),
            showSelectedIcon: false,
            segments: [
              for (final band in ageBands)
                ButtonSegment(value: band, label: Text(t.levelAges(band)), tooltip: t.levelAges(band)),
            ],
            selected: {_band},
            onSelectionChanged: (s) => setState(() => _band = s.first),
          ),
        ),
        const SizedBox(height: 12),
        Text(levels.forBand(_band), key: const Key('level-text'), style: theme.textTheme.bodyLarge),
        if ((question.learningObjective ?? '').isNotEmpty) ...[
          const SizedBox(height: 16),
          Text(t.learningGoal, style: theme.textTheme.titleSmall),
          Text(question.learningObjective!),
        ],
        if (question.sources.isNotEmpty) ...[
          const SizedBox(height: 16),
          Text(t.sourcesTitle, style: theme.textTheme.titleSmall),
          for (final s in question.sources) Text(s.citation, style: theme.textTheme.bodySmall),
        ],
        if (related.isNotEmpty) ...[
          const SizedBox(height: 24),
          Text(t.relatedTitle, style: theme.textTheme.titleMedium),
          for (final r in related)
            QuestionTile(item: r, onOpen: () => openQuestion(context, widget.library, r, widget.ageBand)),
        ],
      ]),
    );
  }
}
