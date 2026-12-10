import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/search_fold.dart';

/// The shared spec for search folding (ADR-0007 section 6, F03-R8). The web portal must pass the same list.
void main() {
  group(
    'foldForSearch: every spelling in a row folds to the same skeleton',
    () {
      const rows = <String, List<String>>{
        'zosto': [
          'зошто',
          'ЗОШТО',
          'Зошто',
          'zosto',
          'zošto',
          'Zošto',
          'zoshto',
        ], // F03 acceptance 5
        'zaba': ['жаба', 'žaba', 'zaba', 'zhaba'],
        'casa': ['чаша', 'čaša', 'casa', 'chasha'],
        'zamija': ['џамија', 'džamija', 'dzamija', 'zamija'],
        'zvezda': ['ѕвезда', 'dzvezda', 'zvezda'],
        'gubre': ['ѓубре', 'gjubre', 'gubre'],
        'ke': ['ќе', 'kje', 'ke'],
        'lubov': ['љубов', 'ljubov', 'lubov'],
        'niva': ['њива', 'njiva', 'niva'],
        'hleb': ['хлеб', 'hleb'],
        'mesecina': ['месечина', 'mesečina', 'mesechina', 'mesecina'],
        'sto e mesecina?': [
          'Што е Месечина?',
          'Što e mesečina?',
          'Sto e mesecina?',
        ],
        'sunce': ['сунце', 'sunce'],
        'koj': ['кој', 'koj'],
      };
      rows.forEach((skeleton, spellings) {
        for (final spelling in spellings) {
          test(
            '"$spelling" -> "$skeleton"',
            () => expect(foldForSearch(spelling), skeleton),
          );
        }
      });
    },
  );

  test(
    'a decomposed š (s + combining caron) folds like the precomposed letter',
    () {
      expect(foldForSearch('zošto'), 'zosto');
    },
  );

  test('stress-marked Macedonian vowels fold to the plain vowel', () {
    expect(foldForSearch('ѝ'), 'i');
    expect(foldForSearch('ѐ'), 'e');
  });

  test(
    'digits, spaces and unknown characters are kept; the folding is idempotent',
    () {
      expect(foldForSearch('3 планети'), '3 planeti');
      for (final s in [
        'зошто',
        'Džamija',
        'Што е Месечина?',
        'Why is the sky blue?',
      ]) {
        expect(foldForSearch(foldForSearch(s)), foldForSearch(s));
      }
    },
  );

  group('searchTokens', () {
    test('splits on anything that is not a letter or digit', () {
      expect(searchTokens('Зошто, небото е сино?'), [
        'zosto',
        'neboto',
        'e',
        'sino',
      ]);
      expect(searchTokens('  3-D   Ѕвезди! '), ['3', 'd', 'zvezdi']);
    });
    test('nothing searchable gives no tokens', () {
      expect(searchTokens(''), isEmpty);
      expect(searchTokens(' ?! -- '), isEmpty);
    });
  });
}
