import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/search_index.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';
import 'learning_flow_test.dart' show openChildHome, resetTests;

Map<String, dynamic> q(
  String id,
  String title, {
  String? answer,
  List<String> tags = const [],
  bool locked = false,
  bool free = true,
}) => {
  ...questionJson(id, title: title, tags: tags, locked: locked, free: free),
  if (!locked && answer != null) 'shortAnswer': answer,
};

final mk = releaseOf('mk', 1, [
  q(
    'q-why',
    'Зошто небото е сино?',
    answer: 'Заради тоа како светлината се распрснува.',
    tags: ['sky'],
  ),
  q(
    'q-moon',
    'Што е Месечина?',
    answer: 'Месечината е природниот сателит на Земјата.',
    tags: ['space'],
  ),
  q(
    'q-sky',
    'Како се формираат облаците?',
    answer: 'Небото е полно со водена пареа, зошто таа се лади.',
    tags: ['weather'],
  ),
  q(
    'q-frog',
    'Зошто жабите квакаат?',
    answer: 'Мажјаците се јавуваат.',
    tags: ['animals'],
  ),
  q(
    'q-vip',
    'Како работи вулканот?',
    locked: true,
    free: false,
    tags: ['premiumtag'],
  ),
]);

ContentLibrary lib() => ContentLibrary('mk', {'mk': mk});
List<String> ids(List<LibraryQuestion> r) => [for (final x in r) x.question.id];

void main() {
  resetTests();
  group('SearchIndex (F04-R8, F03-R8)', () {
    final index = SearchIndex(lib().all);

    test('"zosto" finds "зошто" questions, whatever the spelling (F03 acceptance 5)', () {
      for (final spelling in [
        'zosto',
        'zošto',
        'Zošto',
        'ЗОШТО',
        'зошто',
        'zoshto',
      ]) {
        expect(
          ids(index.search(spelling)),
          containsAll(['q-why', 'q-frog', 'q-sky']),
          reason: spelling,
        );
      }
    });

    test('ranking: title starts with the text, then title words, then short answer', () {
      // q-why and q-frog start with "зошто"; q-sky only has it in the short answer.
      expect(ids(index.search('zosto')), ['q-why', 'q-frog', 'q-sky']);
    });

    test('matching is by word prefix and every typed word must match', () {
      expect(ids(index.search('mesec')), ['q-moon']);
      expect(ids(index.search('зош неб')), [
        'q-why',
        'q-sky',
      ]); // both words in the title, then both in the short answer
      expect(index.search('esec'), isEmpty); // not a word start
      expect(index.search('zosto kompjuter'), isEmpty);
    });

    test('title, short answer, then tags', () {
      expect(ids(index.search('satelit')), ['q-moon']); // short answer
      expect(ids(index.search('weather')), ['q-sky']); // tag only
    });

    test('a locked premium question matches by title only, never by tags', () {
      expect(ids(index.search('vulkan')), ['q-vip']);
      expect(index.search('premiumtag'), isEmpty);
    });

    test('an empty or symbols-only query returns nothing', () {
      expect(index.search(''), isEmpty);
      expect(index.search('  ?! '), isEmpty);
    });

    test('results are capped by limit', () {
      expect(index.search('zosto', limit: 2).length, 2);
    });

    test(
      'a question shown in the fallback language is searched in that language',
      () {
        final library = ContentLibrary('mk', {
          'mk': releaseOf('mk', 1, [q('a', 'Зошто?')]),
          'en': releaseOf('en', 1, [q('b', 'Why is grass green?')]),
        });
        expect(ids(SearchIndex(library.all).search('grass')), ['b']);
      },
    );
  });

  group('search screen', () {
    FakeContentRepository content() =>
        FakeContentRepository(releases: {'mk': mk});

    Future<void> search(WidgetTester tester, String text) async {
      await tester.enterText(find.byKey(const Key('search-field')), text);
      await tester.pumpAndSettle();
    }

    testWidgets('type a Latin spelling, see matching questions, open one', (
      tester,
    ) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await tester.tap(find.byKey(const Key('open-search')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('search-prompt')), findsOneWidget);

      await search(tester, 'zosto');
      expect(find.byKey(const Key('question-q-why')), findsOneWidget);
      expect(find.byKey(const Key('question-q-frog')), findsOneWidget);
      expect(find.byKey(const Key('question-q-moon')), findsNothing);
      expect(find.text('3 questions'), findsOneWidget);

      await tester.tap(find.byKey(const Key('question-q-why')));
      await tester.pumpAndSettle();
      expect(
        find.text('Short q-why'),
        findsNothing,
      ); // the fixture overrides the short answer
      expect(
        find.text('Заради тоа како светлината се распрснува.'),
        findsOneWidget,
      );
    });

    testWidgets('no match shows a friendly message; clear resets', (
      tester,
    ) async {
      await openChildHome(tester, content());
      await tester.tap(find.byKey(const Key('open-search')));
      await tester.pumpAndSettle();
      await search(tester, 'qqq');
      expect(find.byKey(const Key('search-empty')), findsOneWidget);
      await tester.tap(find.byKey(const Key('search-clear')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('search-prompt')), findsOneWidget);
      expect(find.byKey(const Key('search-clear')), findsNothing);
    });

    testWidgets(
      'a locked question shows its title and a lock, and opens the parent prompt, never its text',
      (tester) async {
        await openChildHome(tester, content());
        await tester.tap(find.byKey(const Key('open-search')));
        await tester.pumpAndSettle();
        await search(tester, 'vulkan');
        expect(find.text('Како работи вулканот?'), findsOneWidget);
        expect(find.byIcon(Icons.lock_outline), findsOneWidget);
        await tester.tap(find.byKey(const Key('question-q-vip')));
        await tester.pumpAndSettle();
        expect(find.byKey(const Key('locked-prompt')), findsOneWidget);
        expect(find.byKey(const Key('layer-text-1')), findsNothing);
      },
    );

    testWidgets(
      'the typed text is never sent: events carry ids only, and the keyboard is told not to learn',
      (tester) async {
        final api = FakeLearningRepository();
        await openChildHome(tester, content(), learningApi: api);
        await tester.tap(find.byKey(const Key('open-search')));
        await tester.pumpAndSettle();

        final field = tester.widget<TextField>(
          find.byKey(const Key('search-field')),
        );
        expect(field.enableIMEPersonalizedLearning, false);
        expect(field.enableSuggestions, false);
        expect(field.autocorrect, false);

        await search(tester, 'zosto');
        await tester.tap(find.byKey(const Key('question-q-why')));
        await tester.pumpAndSettle();
        await tester.pageBack();
        await tester.pumpAndSettle();
        await tester.pageBack();
        await tester.pumpAndSettle();

        expect(api.ofType('question_opened').length, 1);
        final sent = jsonEncode(api.accepted);
        expect(sent, isNot(contains('zosto')));
        expect(
          api.accepted.every((e) => e['type'] == 'question_opened'),
          isTrue,
        );
      },
    );

    testWidgets('Macedonian UI strings', (tester) async {
      await openChildHome(tester, content(), locale: const Locale('mk'));
      expect(find.text('Барај прашања'), findsOneWidget);
      await tester.tap(find.byKey(const Key('open-search')));
      await tester.pumpAndSettle();
      expect(find.textContaining('латиница и кирилица'), findsOneWidget);
      await search(tester, 'qqq');
      expect(
        find.text('Нема пронајдени прашања. Пробај друг збор.'),
        findsOneWidget,
      );
    });
  });

  test('search code has no logging, storage, network or analytics calls (F04-R10: queries are never logged)', () {
    final forbidden = RegExp(
      r'\bprint\(|debugPrint|developer\.log|\blog\(|ApiClient|http\.|File\(|SharedPreferences|SecureStorage|record\(|EventType',
    );
    for (final name in [
      'search_fold.dart',
      'search_index.dart',
      'search_screen.dart',
    ]) {
      final source = File('lib/features/learning/$name').readAsStringSync();
      expect(forbidden.hasMatch(source), isFalse, reason: name);
    }
  });
}
