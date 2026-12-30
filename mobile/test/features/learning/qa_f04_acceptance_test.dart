// Independent QA cases for F04 acceptance 7 (search, Cyrillic and Latin) and R9 (locked questions never match on hidden text).
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/search_index.dart';

import '../../support/content_fixtures.dart';

void main() {
  final release = releaseOf('mk', 1, [
    {...questionJson('a', title: 'Зошто небото е сино?'), 'shortAnswer': 'Светлината се распрснува.'},
    {...questionJson('b', title: 'Што е ѓубре?'), 'shortAnswer': 'Отпад.'},
    {...questionJson('c', title: 'Џуџе во шума', tags: ['tajna']), 'shortAnswer': 'Мало суштество.'},
    questionJson('d', title: 'Премиум наслов', locked: true, free: false),
  ]);
  final index = SearchIndex(ContentLibrary('mk', {'mk': release}).all);
  List<String> ids(String q) => [for (final r in index.search(q)) r.question.id];

  test('Latin, diacritic Latin, Cyrillic and mixed case find the same question', () {
    for (final q in ['zosto', 'Zošto', 'ЗОШТО', 'зошто', 'Zoshto', '  zosto  ']) {
      expect(ids(q), contains('a'), reason: q);
    }
  });

  test('Latin digraphs for ѓ and џ/ш match', () {
    expect(ids('gubre'), contains('b'));
    expect(ids('gjubre'), contains('b'));
    expect(ids('zuze'), contains('c'));
    expect(ids('suma'), contains('c'));
  });

  test('empty, punctuation-only and unmatched queries return nothing and do not throw', () {
    expect(ids(''), isEmpty);
    expect(ids('   '), isEmpty);
    expect(ids('?!'), isEmpty);
    expect(ids('qqqqzzzz'), isEmpty);
  });

  test('a locked question matches by title only, never by hidden tags or text', () {
    expect(ids('premium'), ['d']);
    expect(ids('tajna'), ['c']); // tag of an unlocked question matches
  });
}
