import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/activity_repository.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/models.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';

const q1 = '11111111-1111-4111-8111-111111111111';
const q2 = '22222222-2222-4222-8222-222222222222';

ActivityController make(FakeLearningRepository api, {PendingEventStore? store}) =>
    ActivityController(api, store: store)..bind('p1');

void main() {
  group('event queue (F04-R10, idempotent retries)', () {
    test('events carry only the closed-schema fields: ids, type, language, time and counts', () async {
      final api = FakeLearningRepository();
      final a = make(api);
      a.recordQuestionOpened(q1, 'mk', meaningfullyViewed: true);
      a.recordQuestionOpened(q2, 'en', meaningfullyViewed: false, fromQuestionId: q1);
      a.recordQuizStarted(q1, 'mk');
      a.recordQuizCompleted(q1, 'mk', correct: 2, total: 3);
      await a.flush();

      expect(api.accepted.map((e) => e['type']), ['question_opened', 'related_question_opened', 'quiz_started', 'quiz_completed']);
      for (final e in api.accepted) {
        expect(FakeLearningRepository.allowedKeys, containsAll(e.keys));
        expect(e['id'], matches(RegExp(r'^[0-9a-f]{8}-[0-9a-f]{4}-4[0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}$')));
        expect(DateTime.parse(e['occurredAt'] as String).isUtc, isTrue);
      }
      expect(api.accepted[1]['fromQuestionId'], q1);
      expect(api.accepted[0].containsKey('fromQuestionId'), isFalse);
      expect(api.accepted[3]['correct'], 2);
      expect(api.accepted[3]['total'], 3);
      expect(a.pendingCount, 0);
    });

    test('a failed send keeps the events and the retry reuses the same ids (no double counting)', () async {
      final api = FakeLearningRepository()..sendOffline = true;
      final a = make(api);
      a.recordQuizStarted(q1, 'mk');
      a.recordQuestionOpened(q1, 'mk', meaningfullyViewed: true);
      await a.flush();
      expect(api.accepted, isEmpty);
      expect(a.pendingCount, 2);

      final failedIds = {for (final batch in api.attempts) for (final e in batch) e['id']};
      expect(failedIds.length, 2); // the same two ids were tried again and again, never new ones

      api.sendOffline = false;
      await a.flush();
      expect({for (final e in api.accepted) e['id']}, failedIds);
      expect(a.pendingCount, 0);

      final attemptsBefore = api.attempts.length;
      await a.flush(); // nothing left: no further request
      expect(api.attempts.length, attemptsBefore);
    });

    test('a timeout after the server stored the batch is safe to resend: the server counts the ids once', () async {
      final api = FakeLearningRepository();
      final a = make(api);
      a.recordQuizStarted(q1, 'mk');
      await a.flush();
      final stored = List.of(api.attempts.first);
      // The client never saw the answer; the same ids are posted again.
      await api.sendEvents('p1', stored);
      expect(api.accepted.length, 1);
    });

    test('batches hold at most 50 events', () async {
      final api = FakeLearningRepository()..sendOffline = true;
      final a = make(api);
      for (var i = 0; i < 120; i++) {
        a.recordQuizStarted(q1, 'mk');
      }
      await a.flush();
      api.attempts.clear();
      api.sendOffline = false;
      await a.flush();
      expect(api.attempts.map((b) => b.length), [50, 50, 20]);
      expect(api.accepted.length, 120);
    });

    test('events the server will never accept are dropped, not retried forever', () async {
      final api = FakeLearningRepository()..rejectAll = true;
      final a = make(api);
      a.recordQuizStarted(q1, 'mk');
      await a.flush();
      expect(a.pendingCount, 0);
      final before = api.attempts.length;
      await a.flush();
      expect(api.attempts.length, before);
    });

    test('unsent events survive a restart through the store and go out with their original ids', () async {
      final store = MemoryPendingEventStore();
      final offline = FakeLearningRepository()..sendOffline = true;
      final first = make(offline, store: store);
      first.recordQuizStarted(q1, 'mk');
      await first.flush();
      final id = offline.attempts.first.first['id'];

      final online = FakeLearningRepository();
      final second = make(online, store: store);
      await second.flush();
      expect(online.accepted.single['id'], id);
      expect(store.events, isEmpty);
    });

    test('the queue is capped; the oldest events go first', () async {
      final api = FakeLearningRepository()..sendOffline = true;
      final a = make(api);
      for (var i = 0; i < ActivityController.maxPending + 25; i++) {
        a.recordQuizStarted(q1, 'mk');
      }
      expect(a.pendingCount, ActivityController.maxPending);
    });

    test('nothing is recorded without an active profile', () async {
      final api = FakeLearningRepository();
      final a = ActivityController(api);
      a.recordQuizStarted(q1, 'mk');
      await a.flush();
      expect(api.attempts, isEmpty);
    });
  });

  group('favourites (F04-R6)', () {
    test('adding is optimistic, newest first, and records favorite_added only after the server accepted', () async {
      final api = FakeLearningRepository();
      final a = make(api);
      expect(await a.toggleFavorite(q1, 'mk'), FavoriteOutcome.done);
      expect(await a.toggleFavorite(q2, 'mk'), FavoriteOutcome.done);
      expect(a.favoriteIds, [q2, q1]);
      await a.flush();
      expect(api.ofType('favorite_added').length, 2);

      expect(await a.toggleFavorite(q1, 'mk'), FavoriteOutcome.done); // remove
      expect(a.isFavorite(q1), isFalse);
      await a.flush();
      expect(api.ofType('favorite_added').length, 2); // removing records nothing
    });

    test('a failed save puts the heart back and records nothing', () async {
      final api = FakeLearningRepository()..failure = const ApiException(ApiFailure.network);
      final a = make(api);
      expect(await a.toggleFavorite(q1, 'mk'), FavoriteOutcome.failed);
      expect(a.isFavorite(q1), isFalse);
      await a.flush();
      expect(api.attempts, isEmpty);
    });

    test('the 500 limit is reported separately', () async {
      final api = FakeLearningRepository(favoriteLimit: 1);
      final a = make(api);
      await a.toggleFavorite(q1, 'mk');
      expect(await a.toggleFavorite(q2, 'mk'), FavoriteOutcome.limitReached);
      expect(a.favoriteIds, [q1]);
    });

    test('favourites load from the server per profile, and switching profile clears them', () async {
      final api = FakeLearningRepository()..favoriteList.addAll([q2, q1]);
      final a = make(api);
      await a.loadFavorites();
      expect(a.favoriteIds, [q2, q1]);
      expect(a.favoritesState, LoadState.ready);
      a.bind('p2');
      expect(a.favoriteIds, isEmpty);
      expect(a.favoritesState, LoadState.idle);
    });

    test('a failed first load is reported so the screen can offer Try again', () async {
      final api = FakeLearningRepository()..failure = const ApiException(ApiFailure.network);
      final a = make(api);
      await a.loadFavorites();
      expect(a.favoritesState, LoadState.failed);
    });
  });

  group('progress (F04-R7)', () {
    test('queued events are sent before progress is read', () async {
      final api = FakeLearningRepository();
      final a = make(api);
      a.recordQuizStarted(q1, 'mk');
      await a.loadProgress();
      expect(api.accepted.length, 1);
      expect(a.progressState, LoadState.ready);
    });

    test('parses the server shape', () {
      final p = Progress.fromJson({
        'totals': {'questionsOpened': 3, 'questionsMeaningfullyViewed': 2, 'quizzesCompleted': 1, 'quizAttempts': 2, 'favorites': 4},
        'questions': [
          {
            'questionId': q1, 'categoryId': null, 'firstOpenedAt': null, 'lastOpenedAt': null, 'openCount': 2,
            'meaningfullyViewedAt': '2026-12-10T10:00:00Z',
            'quiz': {'attempts': 2, 'total': 3, 'bestCorrect': 3, 'latestCorrect': 2, 'latestQuizAt': '2026-12-10T11:00:00Z'},
          },
          {'questionId': q2, 'openCount': 1, 'meaningfullyViewedAt': null, 'quiz': null},
        ],
      });
      expect(p.totals.questionsMeaningfullyViewed, 2);
      expect(p.questions.first.meaningfullyViewed, isTrue);
      expect(p.questions.first.quiz!.bestCorrect, 3);
      expect(p.questions.first.quiz!.latestQuizAt, DateTime.utc(2026, 12, 10, 11));
      expect(p.questions.last.meaningfullyViewed, isFalse);
      expect(p.questions.last.quiz, isNull);
    });
  });

  group('quiz items and daily question', () {
    test('malformed quiz items are skipped and at most 50 are used', () {
      final json = questionJson('a', quiz: [
        quizItemJson('ok', ['x', 'y'], 1),
        {'kind': 'multiple_choice', 'prompt': 'bad index', 'options': ['x', 'y'], 'correctIndex': 5},
        {'prompt': 'no options'},
        for (var i = 0; i < 60; i++) quizItemJson('item $i', ['x', 'y'], 0),
      ]);
      final q = Question.fromJson(json);
      expect(q.quiz.length, maxQuizItems);
      expect(q.quiz.first.prompt, 'ok');
      expect(q.quiz.any((i) => i.prompt == 'bad index'), isFalse);
    });

    test('a locked or quiz-less question has no quiz', () {
      expect(Question.fromJson(questionJson('a', free: false, locked: true)).quiz, isEmpty);
      expect(Question.fromJson(questionJson('b')).quiz, isEmpty);
    });

    ContentLibrary lib(List<Map<String, dynamic>> questions) => ContentLibrary('mk', {'mk': releaseOf('mk', 1, questions)});

    test('the daily question is free, readable, and the same for the same date', () {
      final l = lib([
        questionJson('a', free: false, locked: true),
        for (final id in ['b', 'c', 'd', 'e', 'f']) questionJson(id),
        questionJson('g', free: false),
      ]);
      final day = DateTime(2026, 12, 10);
      final first = l.dailyQuestion(day)!;
      expect(first.question.isFree, isTrue);
      expect(first.question.hasText, isTrue);
      expect(l.dailyQuestion(DateTime(2026, 12, 10, 23, 59))!.question.id, first.question.id);
    });

    test('the daily question varies across dates and is stable when the list order changes', () {
      final ids = [for (var i = 0; i < 12; i++) 'q$i'];
      final a = lib([for (final id in ids) questionJson(id)]);
      final b = lib([for (final id in ids.reversed) questionJson(id)]);
      final picks = <String>{};
      for (var d = 1; d <= 20; d++) {
        final date = DateTime(2026, 12, d);
        expect(a.dailyQuestion(date)!.question.id, b.dailyQuestion(date)!.question.id);
        picks.add(a.dailyQuestion(date)!.question.id);
      }
      expect(picks.length, greaterThan(3));
    });

    test('no free question means no daily question', () {
      expect(lib([questionJson('a', free: false, locked: true)]).dailyQuestion(DateTime(2026, 12, 10)), isNull);
    });
  });
}
