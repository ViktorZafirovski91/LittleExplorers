/// F03-R8 / F04-R8 search folding (ADR-0007 section 6): one pure function that reduces Macedonian Cyrillic and Latin spellings
/// to the same lower-case Latin "skeleton", so "zosto", "zošto" and "зошто" all become `zosto`.
///
/// This function and its test list (`test/features/learning/search_fold_test.dart`) are the shared spec; the web portal must
/// port both. Digraph detail is deliberately ignored: the goal is "find it", not transliteration.
library;

const _cyrillic = <String, String>{
  'а': 'a',
  'б': 'b',
  'в': 'v',
  'г': 'g',
  'д': 'd',
  'ѓ': 'gj',
  'е': 'e',
  'ж': 'zh',
  'з': 'z',
  'ѕ': 'dz',
  'и': 'i',
  'ј': 'j',
  'к': 'k',
  'л': 'l',
  'љ': 'lj',
  'м': 'm',
  'н': 'n',
  'њ': 'nj',
  'о': 'o',
  'п': 'p',
  'р': 'r',
  'с': 's',
  'т': 't',
  'ќ': 'kj',
  'у': 'u', 'ф': 'f', 'х': 'h', 'ц': 'c', 'ч': 'ch', 'џ': 'dz', 'ш': 'sh',
  // Stress-marked vowels used in Macedonian dictionaries, and common Cyrillic look-alike letters of related languages.
  'ѐ': 'e',
  'ѝ': 'i',
  'ё': 'e',
  'ы': 'i',
  'э': 'e',
  'ъ': '',
  'ь': '',
  'й': 'j',
  'ђ': 'dj',
  'ћ': 'c',
};

const _latin = <String, String>{
  'š': 's',
  'ž': 'z',
  'č': 'c',
  'ć': 'c',
  'đ': 'dj',
  'à': 'a',
  'á': 'a',
  'â': 'a',
  'ä': 'a',
  'è': 'e',
  'é': 'e',
  'ê': 'e',
  'ë': 'e',
  'ì': 'i',
  'í': 'i',
  'î': 'i',
  'ï': 'i',
  'ò': 'o',
  'ó': 'o',
  'ô': 'o',
  'ö': 'o',
  'ù': 'u',
  'ú': 'u',
  'û': 'u',
  'ü': 'u',
};

// Applied last, on the whole string, so Cyrillic and Latin input collapse the same way (a Cyrillic "нј" and Latin "nj" agree).
final _digraphs = <MapEntry<String, String>>[
  const MapEntry('sh', 's'),
  const MapEntry('zh', 'z'),
  const MapEntry('ch', 'c'),
  const MapEntry('gj', 'g'),
  const MapEntry('kj', 'k'),
  const MapEntry('lj', 'l'),
  const MapEntry('nj', 'n'),
  const MapEntry('dz', 'z'),
  const MapEntry('dj', 'd'),
];

/// Combining marks (U+0300 to U+036F), so a decomposed "š" (s + caron) folds like the precomposed letter.
bool _isCombining(int unit) => unit >= 0x300 && unit <= 0x36f;

/// Folds [input] to the search skeleton. Lower-cases, maps Cyrillic and accented Latin letters to base Latin, then collapses the
/// digraphs `sh zh ch gj kj lj nj dz dj`. Other characters are kept as they are (tokenising is [searchTokens]'s job).
String foldForSearch(String input) {
  final lower = input.toLowerCase();
  final out = StringBuffer();
  for (final rune in lower.runes) {
    if (_isCombining(rune)) continue;
    final ch = String.fromCharCode(rune);
    out.write(_cyrillic[ch] ?? _latin[ch] ?? ch);
  }
  var folded = out.toString();
  for (final d in _digraphs) {
    folded = folded.replaceAll(d.key, d.value);
  }
  return folded;
}

final _separators = RegExp(r'[^\p{L}\p{N}]+', unicode: true);

/// The folded words of [input]: letters and digits only, everything else separates.
List<String> searchTokens(String input) => [
  for (final t in foldForSearch(input).split(_separators))
    if (t.isNotEmpty) t,
];
