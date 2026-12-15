import '../language/locale_resolution.dart';
import '../learning/activity_models.dart';
import '../learning/library.dart';
import '../learning/search_fold.dart';

/// A question a parent may report from the dashboard (F05-R5). [item] carries the text in [locale]: the child's learning
/// language, or the language the cached release actually served for it (F03-R6 fallback).
class ReportableQuestion {
  const ReportableQuestion({required this.item, required this.lastOpenedAt});
  final LibraryQuestion item;
  final DateTime? lastOpenedAt;

  String get questionId => item.question.id;
  String get title => item.question.title;

  /// The language sent with the report.
  String get locale => item.language;
}

/// How many questions the picker shows before the parent searches.
const reportPickerRecentLimit = 50;

/// Pure: the questions this child has opened at least once, newest first (F05-R5, R5_REPORT_PICKER_PROPOSAL.md).
///
/// Left out: never opened, locked premium questions (title only: the parent could not have seen an error in text the child
/// never saw), and ids missing from the cached release (archived or not loaded). Ties and unknown dates sort last, then by id.
/// No cap here: the screen shows [reportPickerRecentLimit] and searching reaches all of them.
List<ReportableQuestion> reportableQuestions({required Progress progress, required ContentLibrary library, required String learningLocale}) {
  final out = <ReportableQuestion>[];
  final seen = <String>{};
  for (final p in progress.questions) {
    if (p.openCount < 1 && p.lastOpenedAt == null) continue;
    if (!seen.add(p.questionId)) continue;
    final versions = library.versions(p.questionId); // only versions with readable text: a locked question has none
    if (versions.isEmpty) continue;
    final choice = chooseContentLanguage(requested: learningLocale, approved: [for (final v in versions) v.language]);
    if (choice == null) continue;
    out.add(ReportableQuestion(item: versions.firstWhere((v) => v.language == choice.language), lastOpenedAt: p.lastOpenedAt));
  }
  out.sort((a, b) {
    final x = a.lastOpenedAt, y = b.lastOpenedAt;
    if (x != null && y != null) {
      final byDate = y.compareTo(x);
      if (byDate != 0) return byDate;
    } else if (x != null || y != null) {
      return x == null ? 1 : -1;
    }
    return a.questionId.compareTo(b.questionId);
  });
  return out;
}

/// Title filter, Cyrillic and Latin folded together (F03-R8): every typed word must start a word of the title. An empty query
/// returns the [reportPickerRecentLimit] most recent; a query searches all [questions]. The query stays in memory.
List<ReportableQuestion> filterReportable(List<ReportableQuestion> questions, String query) {
  final words = searchTokens(query);
  if (words.isEmpty) return questions.take(reportPickerRecentLimit).toList();
  return [
    for (final q in questions)
      if (_titleMatches(searchTokens(q.title), words)) q,
  ];
}

bool _titleMatches(List<String> title, List<String> words) => words.every((w) => title.any((t) => t.startsWith(w)));
