import 'dart:async';

import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../../core/images/remote_image.dart';
import '../../core/ui/notes.dart';
import '../language/language_ui.dart';
import 'activity_controller.dart';
import 'bilingual_scope.dart';
import 'learning_screens.dart';
import 'library.dart';
import 'models.dart';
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
  // ADR-0011: the child sees the layers up to their profile band; the rest is one tap away. Both are kept in memory for this
  // view only (nothing stored, no event): how many layers beyond the band were revealed, and which layers are folded.
  late final String _band = defaultBand(widget.ageBand);
  late final int _bandLayers = layerCountForBand(_band);
  int _extra = 0;
  final _folded = <int>{};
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
    showNote(messenger, outcome == FavoriteOutcome.limitReached ? t.favoriteLimit : t.saveFailed);
  }

  int get _visibleLayers => _bandLayers + _extra;

  void _toggleFold(int layer) => setState(() => _folded.contains(layer) ? _folded.remove(layer) : _folded.add(layer));

  /// "Want to know even more?": reveals the next layer, in every language shown at once (same layer index).
  Widget _moreButton(AppLocalizations t, int available) {
    if (_visibleLayers >= available) return const SizedBox.shrink();
    return Align(
      alignment: AlignmentDirectional.centerStart,
      child: OutlinedButton.icon(
        key: const Key('want-more'),
        icon: const Icon(Icons.expand_more),
        label: Text(t.wantMore),
        onPressed: () => setState(() => _extra++),
      ),
    );
  }

  Widget _favoriteButton(AppLocalizations t, String questionId) =>
    ListenableBuilder(
      listenable: widget.activity,
      builder: (context, _) {
        final favorite = widget.activity.isFavorite(questionId);
        return IconButton(
          key: const Key('favorite-toggle'),
          tooltip: favorite ? t.removeFavorite : t.addFavorite,
          isSelected: favorite,
          icon: const Icon(Icons.favorite_border),
          selectedIcon: const Icon(Icons.favorite),
          onPressed: widget.activity.favoritesState == LoadState.ready ? _toggleFavorite : null,
        );
      },
    );

  /// Learning goal, quiz, report, sources and related questions below the layers.
  List<Widget> _footer(AppLocalizations t, ThemeData theme, LibraryQuestion shown, List<LibraryQuestion> related) {
    final question = shown.question;
    return [
      if ((question.learningObjective ?? '').isNotEmpty) ...[
        const SizedBox(height: 16),
        Text(t.learningGoal, style: theme.textTheme.titleSmall),
        Text(question.learningObjective!),
      ],
      if (question.quiz.any((i) => i.layer <= _bandLayers)) ...[
        const SizedBox(height: 24),
        FilledButton.icon(
          key: const Key('start-quiz'),
          icon: const Icon(Icons.quiz_outlined),
          label: Text(t.startQuiz),
          onPressed: () {
            _meaningful = true; // starting the quiz counts as meaningfully viewed
            Navigator.of(context).push(MaterialPageRoute<void>(
              builder: (_) => QuizScreen(item: shown, activity: widget.activity, layerCount: _bandLayers),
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
    ];
  }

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
        _favoriteButton(t, question.id),
      ]),
      body: ListView(controller: _scroll, padding: const EdgeInsets.all(16), children: [
        // Hero (ADR-0012): only for a question whose text is on this device, i.e. never a locked premium one.
        if (question.image != null && question.hasText) ...[
          RemoteImage(key: const Key('question-hero'), image: question.image!, signedIn: !question.isFree),
          const SizedBox(height: 16),
        ],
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
          for (final v in versions)
            Container(
              key: Key('bilingual-${v.language}'),
              margin: const EdgeInsetsDirectional.only(bottom: 16),
              child: _QuestionText(item: v, visible: _visibleLayers, folded: _folded, onFold: _toggleFold, heading: languageName(t, v.language)),
            ),
          _moreButton(t, versions.map((v) => v.question.layers.length).fold(0, (a, b) => a > b ? a : b)),
        ] else ...[
          _QuestionText(key: const Key('single-text'), item: shown, visible: _visibleLayers, folded: _folded, onFold: _toggleFold),
          const SizedBox(height: 12),
          _moreButton(t, shown.question.layers.length),
        ],
        ..._footer(t, theme, shown, related),
      ]),
    );
  }
}

/// Title, fallback label, short answer and the stacked layers of one language version. [visible] is the number of layers shown;
/// [folded] holds the folded layer numbers (1-based); [heading] names the language in the bilingual view.
class _QuestionText extends StatelessWidget {
  const _QuestionText({super.key, required this.item, required this.visible, required this.folded, required this.onFold, this.heading});
  final LibraryQuestion item;
  final int visible;
  final Set<int> folded;
  final void Function(int layer) onFold;
  final String? heading;

  // Step names, not ages (ADR-0011). The MK wording is a placeholder and needs the native reviewer.
  static String _label(AppLocalizations t, int layer) => switch (layer) {
        1 => t.layerSimple,
        2 => t.layerDeeper,
        _ => t.layerBig,
      };

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final question = item.question;
    final layers = question.layers;
    final count = visible < layers.length ? visible : layers.length;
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
      for (var n = 1; n <= count; n++) ...[
        const SizedBox(height: 12),
        _layer(context, t, n, layers[n - 1].text, layers.length),
      ],
    ]);
  }

  Widget _layer(BuildContext context, AppLocalizations t, int n, String text, int total) {
    final theme = Theme.of(context);
    final label = _label(t, n);
    final isFolded = folded.contains(n);
    return Semantics(
      container: true,
      label: t.layerSemantics(n, total, label),
      child: Column(key: Key('layer-$n'), crossAxisAlignment: CrossAxisAlignment.start, children: [
        Row(children: [
          CircleAvatar(radius: 14, child: ExcludeSemantics(child: Text('$n'))),
          const SizedBox(width: 8),
          Expanded(child: Text(label, style: theme.textTheme.titleSmall)),
          TextButton(key: Key('layer-fold-$n'), onPressed: () => onFold(n), child: Text(isFolded ? t.unfoldLayer : t.foldLayer)),
        ]),
        if (!isFolded) Text(text, key: Key('layer-text-$n'), style: theme.textTheme.bodyLarge),
      ]),
    );
  }
}
