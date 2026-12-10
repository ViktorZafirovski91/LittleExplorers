import '../accounts/models.dart';

/// Language a content item is shown in, and whether that is a fallback (F03-R6).
class ContentChoice {
  const ContentChoice(this.language, {required this.isFallback});
  final String language;
  final bool isFallback;
}

/// Maps a device or profile locale tag (`mk`, `mk-MK`, `mk_MK`, `EN`) to a supported language code, else null.
String? matchSupportedLanguage(String? tag) {
  if (tag == null || tag.isEmpty) return null;
  final code = tag.split(RegExp(r'[-_]')).first.toLowerCase();
  return supportedLanguages.contains(code) ? code : null;
}

/// F03-R3: profile learning language, then profile app language, then device locale, then English.
String resolveLanguage({String? learning, String? app, String? device}) =>
    matchSupportedLanguage(learning) ?? matchSupportedLanguage(app) ?? matchSupportedLanguage(device) ?? 'en';

/// F03-R6: decides which language to show for an item. [approved] must hold only languages with an approved
/// translation (the server never sends unapproved text). Returns null when nothing is approved.
ContentChoice? chooseContentLanguage({required String requested, required Iterable<String> approved}) {
  final available = approved.toSet();
  if (available.contains(requested)) return ContentChoice(requested, isFallback: false);
  for (final code in supportedLanguages) {
    if (available.contains(code)) return ContentChoice(code, isFallback: true);
  }
  return null;
}
