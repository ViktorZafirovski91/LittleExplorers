import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../accounts/models.dart';
import '../accounts/ui_helpers.dart';
import '../language/language_ui.dart';
import 'activity_controller.dart';
import 'bilingual_scope.dart';
import 'learning_screens.dart';
import 'library.dart';
import 'quiz_screen.dart';
import 'report_dialog.dart';

/// How long a child must stay on a question in the foreground for it to count as meaningfully viewed (F04-R7).
/// Assumption: ADR-0007 open question 1, recommended answer.
const meaningfulViewDuration = Duration(seconds: 15);

void openQuestion(
  BuildContext context,
  ContentLibrary library,
  LibraryQuestion item,
  String ageBand,
  ActivityController activity, {
  String? fromQuestionId,
}) {
  Navigator.of(context).push(MaterialPageRoute<void>(
    builder: (_) => QuestionScreen(library: library, item: item, ageBand: ageBand, activity: activity, fromQuestionId: fromQuestionId),
  ));
}

/// One question: short answer and the three explanation levels (F04-R2), fallback label (F03-R6), related questions (F04-R4),
/// favourite heart (F04-R6) and the quiz (F04-R5).
class QuestionScreen extends StatefulWidget {
  const QuestionScreen({
    super.key,
    required this.library,
    required this.item,
    required this.ageBand,
    required this.activity,
    this.fromQuestionId,
  });
  final ContentLibrary library;
  final LibraryQuestion item;

  /// The active profile's age band; picks the level shown first.
  final String ageBand;
  final ActivityController activity;

  /// Set when the child came from another question's related list (`related_question_opened`).
  final String? fromQuestionId;

  @override
  State<QuestionScreen> createState() => _QuestionScreenState();
}

class _QuestionScreenState extends State<QuestionScreen> with WidgetsBindingObserver {
  // Kept in memory for this view only (ADR-0007: "remembered per question view").
  late String _band = defaultBand(widget.ageBand);
  final _scroll = ScrollController();

  // F03-R4/R5: the language shown for this question, or null for both at once. In memory for this view only; the question
  // (same id) stays on screen when it changes, so the child keeps their place, quiz and favourite.
  late String? _language = widget.item.language;

  // One question_opened per visit, sent when the child leaves or the app goes to the background.
  bool _meaningful = false;
  bool _reported = false;
  Duration _foreground = Duration.zero;
  DateTime? _resumedAt = DateTime.now();
  Timer? _timer;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    _scroll.addListener(_onScroll);
    _startTimer();
    // The heart must show the server's truth, also when the child never visited the favourites list.
    WidgetsBinding.instance.addPostFrameCallback((_) {
      if (!mounted) return;
      final state = widget.activity.favoritesState;
      if (state == LoadState.idle || state == LoadState.failed) widget.activity.loadFavorites();
    });
  }

  void _startTimer() {
    _timer?.cancel();
    final remaining = meaningfulViewDuration - _foreground;
    if (_meaningful || remaining <= Duration.zero) return;
    _timer = Timer(remaining, () => _meaningful = true);
  }

  void _onScroll() {
    final position = _scroll.position;
    // Only a real scroll to the end counts; a short text that never scrolls relies on the 15 seconds.
    if (position.maxScrollExtent > 0 && position.pixels >= position.maxScrollExtent - 1) _meaningful = true;
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) {
      _resumedAt ??= DateTime.now();
      _startTimer();
      return;
    }
    // Background: stop the foreground clock, and report the visit (the app may never come back).
    final since = _resumedAt;
    if (since != null) _foreground += DateTime.now().difference(since);
    _resumedAt = null;
    _timer?.cancel();
    if (state == AppLifecycleState.paused || state == AppLifecycleState.hidden) _report();
  }

  void _report() {
    if (_reported) return;
    _reported = true;
    final item = widget.item;
    widget.activity.recordQuestionOpened(item.question.id, item.language,
        meaningfullyViewed: _meaningful, fromQuestionId: widget.fromQuestionId);
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    _timer?.cancel();
    _scroll.dispose();
    _report();
    super.dispose();
  }

  /// The version in the chosen language (the first one when both are shown).
  LibraryQuestion get _current {
    final versions = widget.library.versions(widget.item.question.id);
    for (final v in versions) {
      if (v.language == (_language ?? widget.item.language)) return v;
    }
    return widget.item;
  }

  Future<void> _toggleFavorite() async {
    final t = AppLocalizations.of(context)!;
    final messenger = ScaffoldMessenger.of(context);
    final outcome = await widget.activity.toggleFavorite(widget.item.question.id, widget.item.language);
    if (outcome == FavoriteOutcome.done) return;
    messenger
      ..hideCurrentSnackBar()
      ..showSnackBar(SnackBar(content: Text(outcome == FavoriteOutcome.limitReached ? t.favoriteLimit : t.saveFailed)));
  }

  Widget _levelPicker(AppLocalizations t) => Semantics(
        label: t.levelPickerLabel,
        child: SegmentedButton<String>(
          key: const Key('level-picker'),
          showSelectedIcon: false,
          segments: [
            for (final band in ageBands) ButtonSegment(value: band, label: Text(t.levelAges(band)), tooltip: t.levelAges(band)),
          ],
          selected: {_band},
          onSelectionChanged: (s) => setState(() => _band = s.first),
        ),
      );

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final shown = _current;
    final question = shown.question;
    final versions = widget.library.versions(question.id);
    // Parent setting off (F03-R4): no "Both" option, and a view that was already on Both falls back to the question's language.
    final bothAllowed = BilingualScope.enabledOf(context);
    final selected = _language == null && !bothAllowed
        ? (versions.any((v) => v.language == widget.item.language) ? widget.item.language : versions.first.language)
        : _language;
    final bilingual = selected == null && versions.length > 1;
    final related = widget.library.related(question.id);
    return Scaffold(
      appBar: AppBar(title: Text(question.title), actions: [
        ListenableBuilder(
          listenable: widget.activity,
          builder: (context, _) {
            final favorite = widget.activity.isFavorite(question.id);
            return IconButton(
              key: const Key('favorite-toggle'),
              tooltip: favorite ? t.removeFavorite : t.addFavorite,
              isSelected: favorite,
              icon: const Icon(Icons.favorite_border),
              selectedIcon: const Icon(Icons.favorite),
              onPressed: widget.activity.favoritesState == LoadState.ready ? _toggleFavorite : null,
            );
          },
        ),
      ]),
      body: ListView(controller: _scroll, padding: const EdgeInsets.all(16), children: [
        if (versions.length > 1) ...[
          Semantics(
            label: t.languageSwitchLabel,
            child: SegmentedButton<String?>(
              key: const Key('language-switch'),
              showSelectedIcon: false,
              segments: [
                for (final v in versions) ButtonSegment<String?>(value: v.language, label: Text(languageName(t, v.language))),
                if (bothAllowed) ButtonSegment<String?>(value: null, label: Text(t.bothLanguages)),
              ],
              selected: {selected},
              onSelectionChanged: (s) => setState(() => _language = s.first),
            ),
          ),
          const SizedBox(height: 16),
        ],
        if (bilingual) ...[
          _levelPicker(t),
          const SizedBox(height: 16),
          for (final v in versions)
            Container(
              key: Key('bilingual-${v.language}'),
              margin: const EdgeInsetsDirectional.only(bottom: 16),
              child: _QuestionText(item: v, band: _band, heading: languageName(t, v.language)),
            ),
        ] else
          _QuestionText(key: const Key('single-text'), item: shown, band: _band, picker: _levelPicker(t)),
        if ((question.learningObjective ?? '').isNotEmpty) ...[
          const SizedBox(height: 16),
          Text(t.learningGoal, style: theme.textTheme.titleSmall),
          Text(question.learningObjective!),
        ],
        if (question.quiz.isNotEmpty) ...[
          const SizedBox(height: 24),
          FilledButton.icon(
            key: const Key('start-quiz'),
            icon: const Icon(Icons.quiz_outlined),
            label: Text(t.startQuiz),
            onPressed: () {
              _meaningful = true; // starting the quiz counts as meaningfully viewed
              Navigator.of(context).push(MaterialPageRoute<void>(
                builder: (_) => QuizScreen(item: shown, activity: widget.activity),
              ));
            },
          ),
        ],
        if (widget.activity.reports != null) ...[
          const SizedBox(height: 16),
          Align(
            alignment: AlignmentDirectional.centerStart,
            child: TextButton.icon(
              key: const Key('report-problem'),
              icon: const Icon(Icons.flag_outlined),
              label: Text(t.reportProblem),
              onPressed: () => reportProblem(context, widget.activity.reports!, questionId: question.id, locale: shown.language),
            ),
          ),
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
            QuestionTile(
              item: r,
              onOpen: () => openQuestion(context, widget.library, r, widget.ageBand, widget.activity, fromQuestionId: question.id),
            ),
        ],
      ]),
    );
  }
}

/// Title, fallback label, short answer and the chosen level of one language version. With [picker] (single-language view) the
/// level picker sits between the short answer and the level text; [heading] names the language in the bilingual view.
class _QuestionText extends StatelessWidget {
  const _QuestionText({super.key, required this.item, required this.band, this.picker, this.heading});
  final LibraryQuestion item;
  final String band;
  final Widget? picker;
  final String? heading;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final question = item.question;
    return Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
      if (heading != null) Text(heading!, style: theme.textTheme.labelLarge),
      Text(question.title, style: theme.textTheme.headlineSmall),
      if (item.isFallback) ...[
        const SizedBox(height: 8),
        Row(key: const Key('fallback-label'), children: [
          const NotInYourLanguageLabel(),
          const SizedBox(width: 8),
          Expanded(child: Text(t.fallbackLabel(languageName(t, item.language)))),
        ]),
      ],
      if ((question.shortAnswer ?? '').isNotEmpty) ...[
        const SizedBox(height: 12),
        Text(question.shortAnswer!, key: const Key('short-answer'), style: theme.textTheme.titleMedium),
      ],
      if (picker != null) ...[const SizedBox(height: 16), picker!],
      const SizedBox(height: 12),
      Text(question.levels!.forBand(band), key: const Key('level-text'), style: theme.textTheme.bodyLarge),
    ]);
  }
}
