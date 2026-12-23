import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';
import 'learning_flow_test.dart' show openChildHome;

const moon = 'q-moon';
const sun = 'q-sun';

FakeContentRepository content() => FakeContentRepository(releases: {
      'mk': releaseOf('mk', 1, [
        questionJson(moon, tags: ['space'], quiz: threeItemQuiz()),
        questionJson(sun, tags: ['space']),
        questionJson('q-locked', free: false, locked: true),
      ]),
    });

Future<void> openQuestionFromList(WidgetTester tester, String id) async {
  // On a very short screen the category can start below the fold (search, favourites and progress sit above it).
  await tester.scrollUntilVisible(find.byKey(const Key('category-c1')), 100, scrollable: find.byType(Scrollable).first);
  await tester.ensureVisible(find.byKey(const Key('category-c1')));
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(const Key('category-c1')));
  await tester.pumpAndSettle();
  await tester.tap(find.byKey(Key('question-$id')));
  await tester.pumpAndSettle();
}

Future<void> leave(WidgetTester tester) async {
  await tester.pageBack();
  await tester.pumpAndSettle();
}

Future<void> answer(WidgetTester tester, int option) async {
  await tester.tap(find.byKey(Key('quiz-option-$option')));
  await tester.pumpAndSettle();
}

Future<void> tapNext(WidgetTester tester) async {
  await tester.tap(find.byKey(const Key('quiz-next')));
  await tester.pumpAndSettle();
}

void main() {
  heartTests();
  group('question visit events (F04-R7, F04-R10)', () {
    testWidgets('leaving after a quick look sends one question_opened that is not meaningful', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, sun);
      expect(api.accepted, isEmpty); // sent when the child leaves, not on open
      await leave(tester);

      final opened = api.ofType('question_opened');
      expect(opened.length, 1);
      expect(opened.single['questionId'], sun);
      expect(opened.single['language'], 'mk');
      expect(opened.single['meaningfullyViewed'], false);
    });

    testWidgets('staying 15 seconds counts as meaningfully viewed', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, sun);
      await tester.pump(const Duration(seconds: 14));
      await tester.pump(const Duration(seconds: 2));
      await leave(tester);
      expect(api.ofType('question_opened').single['meaningfullyViewed'], true);
    });

    testWidgets('scrolling to the end counts as meaningfully viewed', (tester) async {
      tester.view.physicalSize = const Size(400, 420);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, moon);
      await tester.drag(find.byType(ListView), const Offset(0, -2000));
      await tester.pumpAndSettle();
      await leave(tester);
      expect(api.ofType('question_opened').single['meaningfullyViewed'], true);
    });

    testWidgets('a related question sends related_question_opened with where the child came from', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, moon);
      await tester.ensureVisible(find.byKey(const Key('question-$sun')));
      await tester.tap(find.byKey(const Key('question-$sun')));
      await tester.pumpAndSettle();
      await leave(tester);
      await leave(tester);

      final related = api.ofType('related_question_opened').single;
      expect(related['questionId'], sun);
      expect(related['fromQuestionId'], moon);
      expect(api.ofType('question_opened').single['questionId'], moon);
    });

    testWidgets('events that could not be sent are retried with the same ids once back online', (tester) async {
      final api = FakeLearningRepository()..sendOffline = true;
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, sun);
      await leave(tester);
      await leave(tester); // back to the home
      expect(api.accepted, isEmpty);
      final tried = api.attempts.first.single['id'];

      api.sendOffline = false;
      await tester.tap(find.byKey(const Key('open-progress'))); // opening progress flushes the queue
      await tester.pumpAndSettle();
      expect(api.accepted.single['id'], tried);
    });
  });

  group('quiz (F04-R5)', () {
    List<Map<String, dynamic>> layeredQuiz() => [
          quizItemJson('L1 item', ['Yes', 'No'], 0),
          quizItemJson('L2 item', ['Yes', 'No'], 0, layer: 2),
          quizItemJson('L3 item', ['Yes', 'No'], 0, layer: 3),
        ];
    FakeContentRepository layered() => FakeContentRepository(releases: {
          'mk': releaseOf('mk', 1, [questionJson(moon, quiz: layeredQuiz())]),
        });

    for (final (band, total) in [('5-7', 1), ('8-10', 2), ('11-12', 3)]) {
      testWidgets('quiz shows and counts only items up to the profile band layer ($band: $total)', (tester) async {
        tester.view.physicalSize = const Size(900, 4000);
        tester.view.devicePixelRatio = 1.0;
        addTearDown(tester.view.reset);
        final api = FakeLearningRepository();
        await openChildHome(tester, layered(), ageBand: band, learningApi: api);
        await openQuestionFromList(tester, moon);
        // Peeking at a higher layer does not change the quiz.
        if (band == '5-7') {
          await tester.tap(find.byKey(const Key('want-more')));
          await tester.pumpAndSettle();
        }
        await tester.ensureVisible(find.byKey(const Key('start-quiz')));
        await tester.tap(find.byKey(const Key('start-quiz')));
        await tester.pumpAndSettle();
        expect(find.text('Question 1 of $total'), findsOneWidget, reason: band);
        for (var i = 0; i < total; i++) {
          await answer(tester, 0);
          await tapNext(tester);
        }
        expect(find.text('You got $total of $total right.'), findsOneWidget);
        expect(api.ofType('quiz_completed').single['total'], total);
        expect(api.ofType('quiz_completed').single['correct'], total);
      });
    }

    testWidgets('no item within the band layer: the quiz step is skipped', (tester) async {
      final repo = FakeContentRepository(releases: {
        'mk': releaseOf('mk', 1, [
          questionJson(moon, quiz: [quizItemJson('Only L2', ['Yes', 'No'], 0, layer: 2)]),
        ]),
      });
      await openChildHome(tester, repo, ageBand: '5-7');
      await openQuestionFromList(tester, moon);
      expect(find.byKey(const Key('start-quiz')), findsNothing);
    });

    testWidgets('a question without a quiz skips the quiz step', (tester) async {
      await openChildHome(tester, content());
      await openQuestionFromList(tester, sun);
      expect(find.byKey(const Key('start-quiz')), findsNothing);
    });

    testWidgets('instant feedback, no pass or fail, score x of y, retake allowed; started and completed are recorded', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, moon);
      await tester.ensureVisible(find.byKey(const Key('start-quiz')));
      await tester.tap(find.byKey(const Key('start-quiz')));
      await tester.pumpAndSettle();

      expect(find.text('Question 1 of 3'), findsOneWidget);
      expect(find.text('Which is a moon?'), findsOneWidget);
      expect(find.byKey(const Key('quiz-feedback')), findsNothing);
      await answer(tester, 0); // right
      expect(find.text("That's right!"), findsOneWidget);
      // The item is locked after answering.
      await tester.tap(find.byKey(const Key('quiz-option-1')), warnIfMissed: false);
      await tester.pumpAndSettle();
      expect(find.text("That's right!"), findsOneWidget);
      await tapNext(tester);

      expect(find.text('Question 2 of 3'), findsOneWidget);
      await answer(tester, 1); // wrong
      expect(find.text('Not quite. The right answer is: One'), findsOneWidget);
      await tapNext(tester);

      expect(find.text('Question 3 of 3'), findsOneWidget);
      await answer(tester, 1); // true/false, right
      expect(find.text('See how I did'), findsOneWidget);
      await tapNext(tester);

      expect(find.byKey(const Key('quiz-result')), findsOneWidget);
      expect(find.text('You got 2 of 3 right.'), findsOneWidget);
      expect(find.textContaining('pass', findRichText: true), findsNothing);
      expect(find.textContaining('fail', findRichText: true), findsNothing);
      expect(api.ofType('quiz_started').length, 1);
      expect(api.ofType('quiz_completed').single['correct'], 2);
      expect(api.ofType('quiz_completed').single['total'], 3);

      await tester.tap(find.byKey(const Key('quiz-retake')));
      await tester.pumpAndSettle();
      expect(find.text('Question 1 of 3'), findsOneWidget);
      for (var i = 0; i < 3; i++) {
        await answer(tester, 0);
        await tapNext(tester);
      }
      expect(find.text('You got 2 of 3 right.'), findsOneWidget); // 0 is right for items 1 and 2, wrong for item 3
      expect(api.ofType('quiz_completed').length, 2);

      await tester.tap(find.byKey(const Key('quiz-back')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('layer-text-1')), findsOneWidget);
    });

    testWidgets('starting the quiz makes the visit meaningfully viewed even after a quick look', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, moon);
      await tester.ensureVisible(find.byKey(const Key('start-quiz')));
      await tester.tap(find.byKey(const Key('start-quiz')));
      await tester.pumpAndSettle();
      await leave(tester); // abandon the quiz
      await leave(tester);

      expect(api.ofType('quiz_started').length, 1);
      expect(api.ofType('quiz_completed'), isEmpty);
      expect(api.ofType('question_opened').single['meaningfullyViewed'], true);
    });
  });

  group('favourites (F04-R6)', () {
    testWidgets('the heart saves a favourite, the list shows it, and removing works', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, sun);
      await tester.tap(find.byKey(const Key('favorite-toggle')));
      await tester.pumpAndSettle();
      expect(api.favoriteList, [sun]);
      expect(find.byIcon(Icons.favorite), findsOneWidget);
      await leave(tester);
      await leave(tester);

      await tester.tap(find.byKey(const Key('open-favorites')));
      await tester.pumpAndSettle();
      expect(find.text('Title q-sun'), findsOneWidget);
      expect(api.ofType('favorite_added').single['questionId'], sun);

      await tester.tap(find.byKey(const Key('unfavorite-$sun')));
      await tester.pumpAndSettle();
      expect(api.favoriteList, isEmpty);
      expect(find.byKey(const Key('no-favorites')), findsOneWidget);
    });

    testWidgets('favourites already on the server are listed newest first and survive a fresh start', (tester) async {
      final api = FakeLearningRepository()..favoriteList.addAll([sun, moon]);
      await openChildHome(tester, content(), learningApi: api);
      await tester.tap(find.byKey(const Key('open-favorites')));
      await tester.pumpAndSettle();
      final titles = tester.widgetList<Text>(find.textContaining('Title q-')).map((t) => t.data).toList();
      expect(titles, ['Title q-sun', 'Title q-moon']);
    });

    testWidgets('a failed save undoes the heart and says so', (tester) async {
      final api = FakeLearningRepository();
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, sun);
      api.failure = const ApiException(ApiFailure.network);
      await tester.tap(find.byKey(const Key('favorite-toggle')));
      await tester.pumpAndSettle();
      expect(find.byIcon(Icons.favorite), findsNothing);
      expect(find.text("That didn't work. Check your internet and try again."), findsOneWidget);
    });

    testWidgets('the favourites limit has its own message', (tester) async {
      final api = FakeLearningRepository(favoriteLimit: 0);
      await openChildHome(tester, content(), learningApi: api);
      await openQuestionFromList(tester, sun);
      await tester.tap(find.byKey(const Key('favorite-toggle')));
      await tester.pumpAndSettle();
      expect(find.textContaining('lot of favourites'), findsOneWidget);
    });

    testWidgets('a favourites list that cannot load offers Try again', (tester) async {
      final api = FakeLearningRepository()..failure = const ApiException(ApiFailure.network);
      await openChildHome(tester, content(), learningApi: api);
      await tester.tap(find.byKey(const Key('open-favorites')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('favorites-problem')), findsOneWidget);
      api
        ..failure = null
        ..favoriteList.add(sun);
      await tester.tap(find.byKey(const Key('favorites-retry')));
      await tester.pumpAndSettle();
      expect(find.text('Title q-sun'), findsOneWidget);
    });
  });

  group('daily question (F04-R1)', () {
    testWidgets('the home shows the question of the day, free only, and it opens', (tester) async {
      final date = DateTime(2026, 12, 10, 9);
      final expected = ContentLibrary('mk', {'mk': content().releases['mk']!}).dailyQuestion(date)!;
      expect(expected.question.isFree, isTrue);
      await openChildHome(tester, content(), now: () => date);

      expect(find.text('Question of the day'), findsOneWidget);
      expect(find.descendant(of: find.byKey(const Key('daily-question')), matching: find.text(expected.question.title)), findsOneWidget);
      await tester.tap(find.byKey(const Key('daily-question')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('layer-text-1')), findsOneWidget);
    });

    testWidgets('no free question: no daily card, the rest of the home still works', (tester) async {
      final locked = FakeContentRepository(releases: {
        'mk': releaseOf('mk', 1, [questionJson('x', free: false, locked: true)]),
      });
      await openChildHome(tester, locked);
      expect(find.byKey(const Key('daily-question')), findsNothing);
      expect(find.byKey(const Key('category-c1')), findsOneWidget);
    });
  });

  group('progress (F04-R7)', () {
    testWidgets('shows what was explored, categories from the release, and quiz scores, with no rewards', (tester) async {
      final api = FakeLearningRepository()
        ..progressResult = Progress.fromJson({
          'totals': {'questionsOpened': 2, 'questionsMeaningfullyViewed': 1, 'quizzesCompleted': 1, 'quizAttempts': 2, 'favorites': 3},
          'questions': [
            {
              'questionId': moon, 'openCount': 2, 'meaningfullyViewedAt': '2026-12-10T10:00:00Z',
              'quiz': {'attempts': 2, 'total': 3, 'bestCorrect': 3, 'latestCorrect': 2},
            },
            {'questionId': sun, 'openCount': 1, 'meaningfullyViewedAt': null, 'quiz': null},
          ],
        });
      await openChildHome(tester, content(), learningApi: api);
      await tester.tap(find.byKey(const Key('open-progress')));
      await tester.pumpAndSettle();

      String stat(String key) => tester.widget<Semantics>(find.descendant(of: find.byKey(Key(key)), matching: find.byType(Semantics)).first).properties.label!;
      expect(stat('stat-explored'), 'Questions explored: 1');
      expect(stat('stat-quizzes'), 'Quizzes finished: 1');
      expect(stat('stat-categories'), 'Categories explored: 1');
      expect(stat('stat-favorites'), 'Favourites: 3');
      expect(find.text('1 of 3'), findsOneWidget); // category c1 holds three questions, one viewed
      expect(find.text('Best: 3 of 3 · Last: 2 of 3'), findsOneWidget);
      expect(find.text('Title q-moon'), findsOneWidget);
      expect(find.textContaining('streak', findRichText: true), findsNothing);
      expect(find.textContaining('badge', findRichText: true), findsNothing);
    });

    testWidgets('a child who has done nothing yet sees a friendly empty state', (tester) async {
      await openChildHome(tester, content());
      await tester.tap(find.byKey(const Key('open-progress')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('progress-empty')), findsOneWidget);
    });

    testWidgets('progress that cannot load offers Try again', (tester) async {
      final api = FakeLearningRepository()..failure = const ApiException(ApiFailure.network);
      await openChildHome(tester, content(), learningApi: api);
      await tester.tap(find.byKey(const Key('open-progress')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('progress-problem')), findsOneWidget);
      api.failure = null;
      await tester.tap(find.byKey(const Key('progress-retry')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('progress-empty')), findsOneWidget);
    });
  });

  group('Macedonian strings', () {
    testWidgets('home, quiz and progress are translated', (tester) async {
      await openChildHome(tester, content(), locale: const Locale('mk'), now: () => DateTime(2026, 12, 10));
      expect(find.text('Прашање на денот'), findsOneWidget);
      expect(find.text('Мои омилени'), findsOneWidget);
      await openQuestionFromList(tester, moon);
      await tester.ensureVisible(find.byKey(const Key('start-quiz')));
      await tester.tap(find.byKey(const Key('start-quiz')));
      await tester.pumpAndSettle();
      expect(find.text('Прашање 1 од 3'), findsOneWidget);
      await answer(tester, 1);
      expect(find.text('Не баш. Точниот одговор е: Luna'), findsOneWidget);
    });
  });
}

void heartTests() {
  testWidgets('a question that is already a favourite opens with a filled heart and a tap removes it', (tester) async {
    final api = FakeLearningRepository()..favoriteList.add(sun);
    await openChildHome(tester, content(), learningApi: api);
    await openQuestionFromList(tester, sun);
    expect(find.byIcon(Icons.favorite), findsOneWidget);
    await tester.tap(find.byKey(const Key('favorite-toggle')));
    await tester.pumpAndSettle();
    expect(api.favoriteList, isEmpty);
    expect(api.ofType('favorite_added'), isEmpty); // no duplicate event for something already saved
  });
}
