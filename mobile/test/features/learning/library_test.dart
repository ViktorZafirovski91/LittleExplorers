import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/models.dart';

import '../../support/content_fixtures.dart';

void main() {
  group('related questions (F04-R4)', () {
    final library = ContentLibrary('mk', {
      'mk': releaseOf('mk', 1, [
        questionJson('a', tags: ['moon', 'sun']),
        questionJson('b', tags: ['moon']),
        questionJson('c', tags: ['moon', 'sun']),
        questionJson('d', tags: []),
        questionJson('e', category: 'c2', tags: ['sun']),
        questionJson('f', category: 'c2'),
        questionJson('g', tags: []),
        questionJson('h', tags: []),
      ], categories: [
        {'id': 'c1', 'slug': 's', 'name': 'One'},
        {'id': 'c2', 'slug': 't', 'name': 'Two'},
      ]),
    });

    test('most shared tags first, then fewer, then same category, stable by id, capped at 5', () {
      expect(library.related('a').map((q) => q.question.id), ['c', 'b', 'e', 'd', 'g']);
    });

    test('never empty while another question exists in the category', () {
      expect(library.related('d').map((q) => q.question.id), ['a', 'b', 'c', 'g', 'h']);
      expect(library.related('f').map((q) => q.question.id), ['e']);
    });

    test('a lone question has none; an unknown id has none', () {
      final alone = ContentLibrary('mk', {'mk': releaseOf('mk', 1, [questionJson('x')])});
      expect(alone.related('x'), isEmpty);
      expect(alone.related('nope'), isEmpty);
    });
  });

  group('language fallback (F03-R6)', () {
    final library = ContentLibrary('en', {
      'en': releaseOf('en', 1, [questionJson('a', suffix: ' EN')]),
      'mk': releaseOf('mk', 1, [questionJson('a', suffix: ' MK'), questionJson('b', suffix: ' MK')],
          categories: [
            {'id': 'c1', 'slug': 's', 'name': 'Вселена'},
            {'id': 'c9', 'slug': 'x', 'name': 'Само МК'},
          ]),
    });

    test('a question approved in the learning language is shown in it', () {
      final a = library.byId('a')!;
      expect(a.language, 'en');
      expect(a.isFallback, isFalse);
      expect(a.question.title, 'Title a EN');
    });

    test('a question missing there is shown in the fallback language with the flag set', () {
      final b = library.byId('b')!;
      expect(b.language, 'mk');
      expect(b.isFallback, isTrue);
    });

    test('categories come from the learning language first, then fallback-only ones', () {
      expect(library.categories.map((c) => c.id), ['c1', 'c9']);
      expect(library.categories.first.name, 'Space en');
    });

    test('works when the learning-language release is missing altogether', () {
      final onlyMk = ContentLibrary('en', {'mk': releaseOf('mk', 1, [questionJson('a')])});
      expect(onlyMk.all.single.isFallback, isTrue);
    });
  });

  test('default level follows the profile age band; unknown band uses the middle level (F04-R2)', () {
    expect(defaultBand('5-7'), '5-7');
    expect(defaultBand('11-12'), '11-12');
    expect(defaultBand('???'), '8-10');
    final levels = releaseOf('mk', 1, [questionJson('a')]).questions.single.levels!;
    expect(levels.forBand('5-7'), 'Kid a');
    expect(levels.forBand('8-10'), 'Mid a');
    expect(levels.forBand('11-12'), 'Teen a');
  });

  test('layer count per band: 5-7 one, 8-10 two, 11-12 three, unknown two (ADR-0011)', () {
    expect([for (final b in ['5-7', '8-10', '11-12', '???']) layerCountForBand(b)], [1, 2, 3, 2]);
  });

  test('layers are parsed in order; a release with only legacy levels yields the same three layers', () {
    final fresh = releaseOf('mk', 1, [questionJson('a')]).questions.single;
    expect(fresh.layers.map((l) => (l.band, l.text)), [('5-7', 'Kid a'), ('8-10', 'Mid a'), ('11-12', 'Teen a')]);
    final legacy = releaseOf('mk', 1, [questionJson('a', legacyLevelsOnly: true)]).questions.single;
    expect(legacy.layers.map((l) => (l.band, l.text)), [('5-7', 'Kid a'), ('8-10', 'Mid a'), ('11-12', 'Teen a')]);
    expect(legacy.hasText, isTrue);
    expect(releaseOf('mk', 1, [questionJson('b', free: false, locked: true)]).questions.single.layers, isEmpty);
  });

  test('a quiz item without a layer is layer 1; an invalid layer counts as 1', () {
    expect(QuizItem.tryParse(quizItemJson('p', ['a', 'b'], 0))!.layer, 1);
    expect(QuizItem.tryParse(quizItemJson('p', ['a', 'b'], 0, layer: 3))!.layer, 3);
    expect(QuizItem.tryParse(quizItemJson('p', ['a', 'b'], 0, layer: 9))!.layer, 1);
  });

  test('a question without an explicit isFree: true counts as locked (fail-safe)', () {
    final q = releaseOf('mk', 1, [
      {...questionJson('a'), 'isFree': null},
    ]).questions.single;
    expect(q.isFree, isFalse);
  });
}
