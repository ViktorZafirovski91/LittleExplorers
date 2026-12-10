import 'library.dart';
import 'search_fold.dart';

class _Entry {
  _Entry(
    this.item, {
    required this.title,
    required this.titleTokens,
    required this.bodyTokens,
    required this.tagTokens,
  });
  final LibraryQuestion item;
  final String title; // folded, single-spaced
  final List<String> titleTokens;
  final List<String> bodyTokens; // short answer
  final List<String> tagTokens;
}

/// On-device search over the cached release (F04-R8, ADR-0007 section 6). Built in memory from the questions the child can see;
/// the query is never sent, stored or logged anywhere (this class has no I/O at all).
///
/// Matching: every word the child typed must be the start of a word in the question (so "зош" finds "зошто"). Ranking:
/// title starts with the typed text, then all words in the title, then title + short answer, then title + short answer + tags;
/// ties by folded title, then id. A locked premium question is indexed by its title only (F04-R9: nothing else is shown, so
/// nothing else may make it match).
class SearchIndex {
  SearchIndex(Iterable<LibraryQuestion> questions)
    : _entries = [for (final q in questions) _entryOf(q)];

  final List<_Entry> _entries;

  static _Entry _entryOf(LibraryQuestion item) {
    final q = item.question;
    final titleTokens = searchTokens(q.title);
    final locked = !q.hasText;
    return _Entry(
      item,
      title: titleTokens.join(' '),
      titleTokens: titleTokens,
      bodyTokens: locked ? const [] : searchTokens(q.shortAnswer ?? ''),
      tagTokens: locked
          ? const []
          : [for (final t in q.tags) ...searchTokens(t)],
    );
  }

  /// Questions matching [query], best first. Empty for a query with no letters or digits.
  List<LibraryQuestion> search(String query, {int limit = 100}) {
    final words = searchTokens(query);
    if (words.isEmpty) return const [];
    final phrase = words.join(' ');
    final hits = <(int, _Entry)>[];
    for (final e in _entries) {
      final rank = _rank(e, words, phrase);
      if (rank != null) hits.add((rank, e));
    }
    hits.sort((a, b) {
      if (a.$1 != b.$1) return a.$1.compareTo(b.$1);
      final byTitle = a.$2.title.compareTo(b.$2.title);
      return byTitle != 0
          ? byTitle
          : a.$2.item.question.id.compareTo(b.$2.item.question.id);
    });
    return [for (final h in hits.take(limit)) h.$2.item];
  }

  static bool _allMatch(List<String> words, List<String> pool) =>
      words.every((w) => pool.any((t) => t.startsWith(w)));

  static int? _rank(_Entry e, List<String> words, String phrase) {
    if (e.title.startsWith(phrase)) return 0;
    if (_allMatch(words, e.titleTokens)) return 1;
    final withBody = [...e.titleTokens, ...e.bodyTokens];
    if (_allMatch(words, withBody)) return 2;
    if (_allMatch(words, [...withBody, ...e.tagTokens])) return 3;
    return null;
  }
}
