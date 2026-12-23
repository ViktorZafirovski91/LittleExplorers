import 'package:material_ui/material_ui.dart';

import '../../core/theme/characters.dart';
import '../../l10n/app_localizations.dart';
import 'activity_controller.dart';
import 'learning_screens.dart';
import 'library.dart';
import 'question_screen.dart';
import 'search_index.dart';

/// Typed search over titles and short answers (F04-R8), with Cyrillic and Latin spellings folded together (F03-R8).
///
/// Privacy (ADR-0007 sections 5 and 6): the typed text stays in this widget. It is not sent anywhere, not stored, not logged, not
/// an event and not part of a route name; opening a result sends the usual `question_opened` event with the question id only.
/// The keyboard is asked not to learn from what a child types. Locked premium questions appear by title with the lock (F04-R9).
class SearchScreen extends StatefulWidget {
  const SearchScreen({
    super.key,
    required this.library,
    required this.activity,
    required this.ageBand,
  });
  final ContentLibrary library;
  final ActivityController activity;
  final String ageBand;

  @override
  State<SearchScreen> createState() => _SearchScreenState();
}

class _SearchScreenState extends State<SearchScreen> {
  late final SearchIndex _index = SearchIndex(widget.library.all);
  final _controller = TextEditingController();
  List<LibraryQuestion> _results = const [];

  @override
  void dispose() {
    _controller.dispose();
    super.dispose();
  }

  void _onChanged(String text) =>
      setState(() => _results = _index.search(text));

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final typed = _controller.text.trim().isNotEmpty;
    return Scaffold(
      appBar: AppBar(
        title: TextField(
          key: const Key('search-field'),
          controller: _controller,
          autofocus: true,
          autocorrect: false,
          enableSuggestions: false,
          enableIMEPersonalizedLearning: false,
          textInputAction: TextInputAction.search,
          decoration: InputDecoration(
            hintText: t.searchHint,
            border: InputBorder.none,
          ),
          onChanged: _onChanged,
        ),
        actions: [
          if (typed)
            IconButton(
              key: const Key('search-clear'),
              tooltip: t.searchClear,
              icon: const Icon(Icons.close),
              onPressed: () {
                _controller.clear();
                _onChanged('');
              },
            ),
        ],
      ),
      body: !typed
          ? _Message(key: const Key('search-prompt'), text: t.searchPrompt)
          : _results.isEmpty
          ? MascotEmptyState(key: const Key('search-empty'), message: t.searchNoResults)
          : Column(
              children: [
                Padding(
                  padding: const EdgeInsets.fromLTRB(16, 8, 16, 0),
                  child: Align(
                    alignment: AlignmentDirectional.centerStart,
                    child: Semantics(
                      liveRegion: true,
                      child: Text(
                        t.questionCount(_results.length),
                        key: const Key('search-count'),
                      ),
                    ),
                  ),
                ),
                Expanded(
                  child: ListView.builder(
                    itemCount: _results.length,
                    itemBuilder: (context, i) => QuestionTile(
                      item: _results[i],
                      onOpen: () => openQuestion(
                        context,
                        widget.library,
                        _results[i],
                        widget.ageBand,
                        widget.activity,
                      ),
                    ),
                  ),
                ),
              ],
            ),
    );
  }
}

class _Message extends StatelessWidget {
  const _Message({super.key, required this.text});
  final String text;

  @override
  Widget build(BuildContext context) => Center(
    child: Padding(
      padding: const EdgeInsets.all(24),
      child: Text(text, textAlign: TextAlign.center),
    ),
  );
}
