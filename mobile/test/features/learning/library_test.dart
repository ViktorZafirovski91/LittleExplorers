import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/library.dart';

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

  test('a question without an explicit isFree: true counts as locked (fail-safe)', () {
    final q = releaseOf('mk', 1, [
      {...questionJson('a'), 'isFree': null},
    ]).questions.single;
    expect(q.isFree, isFalse);
  });
}
