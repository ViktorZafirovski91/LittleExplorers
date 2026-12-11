import 'package:crypto/crypto.dart';

import '../accounts/models.dart';
import '../language/locale_resolution.dart';
import 'models.dart';

/// A question as shown to a child: the text in [language], and whether that is a fallback for the learning language.
class LibraryQuestion {
  const LibraryQuestion(this.question, this.language, {required this.isFallback});
  final Question question;
  final String language;
  final bool isFallback;
}

/// The questions of the loaded releases, merged by language-neutral id (F03-R6, ADR-0007 section 1).
class ContentLibrary {
  ContentLibrary(this.requested, Map<String, Release> releases)
      : _index = {
          for (final e in releases.entries) e.key: {for (final q in e.value.questions) q.id: q},
        } {
    final categoryNames = <String, String>{};
    final order = [requested, ...supportedLanguages.where((l) => l != requested)];
    for (final language in order) {
      final release = releases[language];
      if (release == null) continue;
      for (final c in release.categories) {
        categoryNames.putIfAbsent(c.id, () => c.name);
      }
      for (final q in release.questions) {
        if (_byId.containsKey(q.id)) continue;
        final approved = [for (final e in _index.entries) if (e.value.containsKey(q.id)) e.key];
        final choice = chooseContentLanguage(requested: requested, approved: approved)!; // this release has it
        _byId[q.id] = LibraryQuestion(_index[choice.language]![q.id]!, choice.language, isFallback: choice.isFallback);
      }
    }
    categories = [for (final e in categoryNames.entries) Category(id: e.key, name: e.value)];
  }

  /// The learning language.
  final String requested;
  final Map<String, Map<String, Question>> _index;
  final Map<String, LibraryQuestion> _byId = {};
  late final List<Category> categories;

  List<LibraryQuestion> get all => _byId.values.toList();
  LibraryQuestion? byId(String id) => _byId[id];

  /// F03-R4/R5: the same question (same language-neutral id) in every language that has readable text for it, learning
  /// language first. Only questions already in the loaded releases appear, so unapproved text is never offered.
  List<LibraryQuestion> versions(String id) {
    final order = [requested, ...supportedLanguages.where((l) => l != requested)];
    return [
      for (final language in order)
        if (_index[language]?[id] case final q? when q.hasText) LibraryQuestion(q, language, isFallback: language != requested),
    ];
  }

  List<LibraryQuestion> inCategory(String categoryId) => [for (final q in _byId.values) if (q.question.categoryId == categoryId) q];

  /// F04-R1 daily question (ADR-0007 section 1): the free question with text whose hash of (date, id) is lowest, so it is the
  /// same for everyone on a date, works offline and rarely changes when questions are added. The date is the device's local
  /// calendar day. Null when no free question exists.
  LibraryQuestion? dailyQuestion(DateTime date) {
    final day = '${date.year.toString().padLeft(4, '0')}-${date.month.toString().padLeft(2, '0')}-${date.day.toString().padLeft(2, '0')}';
    LibraryQuestion? best;
    String? bestHash;
    for (final q in _byId.values) {
      if (!q.question.isFree || !q.question.hasText) continue;
      final hash = sha256.convert('$day|${q.question.id}'.codeUnits).toString();
      if (bestHash == null || hash.compareTo(bestHash) < 0) {
        best = q;
        bestHash = hash;
      }
    }
    return best;
  }

  /// F04-R4: questions sharing tags first (most shared first), then the same category; stable by id; at most [limit].
  List<LibraryQuestion> related(String id, {int limit = 5}) {
    final source = _byId[id]?.question;
    if (source == null) return const [];
    final tags = source.tags.toSet();
    final others = _byId.values.where((q) => q.question.id != id).toList();
    int shared(LibraryQuestion q) => q.question.tags.where(tags.contains).length;
    int byId(LibraryQuestion a, LibraryQuestion b) => a.question.id.compareTo(b.question.id);

    final byTags = others.where((q) => shared(q) > 0).toList()
      ..sort((a, b) => shared(b) != shared(a) ? shared(b).compareTo(shared(a)) : byId(a, b));
    final sameCategory = others.where((q) => q.question.categoryId == source.categoryId && shared(q) == 0).toList()..sort(byId);
    return [...byTags, ...sameCategory].take(limit).toList();
  }
}

/// F04-R2: the level a child sees first. Profile age band, or the middle level if the band is unknown.
String defaultBand(String profileAgeBand) => ageBands.contains(profileAgeBand) ? profileAgeBand : ageBands[1];
