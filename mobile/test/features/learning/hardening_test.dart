import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/activity_repository.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/models.dart';
import 'package:little_explorers/features/learning/search_index.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';
import '../../support/fake_repository.dart';

const q1 = '11111111-1111-4111-8111-111111111111';

class _BrokenStore implements PendingEventStore {
  @override
  Future<List<PendingEvent>> read() async => [];
  @override
  Future<void> write(List<PendingEvent> events) async => throw Exception('disk full');
}

void main() {
  group('deleted data does not stay on the device (ADR-0003, F04-R10)', () {
    test('discarding a profile drops only its unsent events, in memory and in the store', () async {
      final store = MemoryPendingEventStore();
      final api = FakeLearningRepository()..sendOffline = true;
      final a = ActivityController(api, store: store)..bind('p1');
      a.recordQuizStarted(q1, 'mk');
      await a.flush();
      a.bind('p2');
      a.recordQuizStarted(q1, 'mk');
      await a.flush();
      expect(store.events.map((e) => e.profileId), ['p1', 'p2']);

      await a.discardPending(profileIds: {'p1'});
      expect(a.pendingCount, 1);
      expect(store.events.map((e) => e.profileId), ['p2']);
      expect(a.profileId, 'p2'); // another profile is still active
    });

    test('discarding the active profile unbinds it, and nothing new is recorded for it', () async {
      final store = MemoryPendingEventStore();
      final api = FakeLearningRepository()..sendOffline = true;
      final a = ActivityController(api, store: store)..bind('p1');
      a.recordQuizStarted(q1, 'mk');
      await a.flush();
      await a.discardPending(profileIds: {'p1'});
      expect(a.profileId, isNull);
      a.recordQuizStarted(q1, 'mk');
      expect(a.pendingCount, 0);
      expect(store.events, isEmpty);
    });

    test('discarding everything (account deletion) empties the queue and the store, even before the store was read', () async {
      final store = MemoryPendingEventStore();
      final offline = FakeLearningRepository()..sendOffline = true;
      final first = ActivityController(offline, store: store)..bind('p1');
      first.recordQuizStarted(q1, 'mk');
      await first.flush();
      expect(store.events, isNotEmpty);

      final restarted = ActivityController(FakeLearningRepository(), store: store)..bind('p1');
      await restarted.discardPending();
      expect(restarted.pendingCount, 0);
      expect(store.events, isEmpty);
    });

    test('the session reports a deleted profile and a deleted account', () async {
      final repo = FakeAccountsRepository(signedIn: true);
      final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'));
      final erased = <Set<String>?>[];
      controller.onDataErased = erased.add;

      await controller.deleteProfile('p9');
      await controller.deleteAccount('Correct-Horse-9');
      expect(erased, [
        {'p9'},
        null,
      ]);
    });

    test('a wrong password reports nothing as erased', () async {
      final repo = FakeAccountsRepository(signedIn: true);
      final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'));
      var calls = 0;
      controller.onDataErased = (_) => calls++;
      await expectLater(controller.deleteAccount('wrong'), throwsA(isA<ApiException>()));
      expect(calls, 0);
    });
  });

  group('robustness', () {
    test('a store that cannot write does not raise an uncaught error when an event is recorded', () async {
      final a = ActivityController(FakeLearningRepository(), store: _BrokenStore())..bind('p1');
      a.recordQuizStarted(q1, 'mk');
      await Future<void>.delayed(Duration.zero);
      expect(a.pendingCount, 1); // still queued in memory
    });
  });

  group('performance on a large release (F04 brief: interactive < 2 s; budget is deliberately loose for CI)', () {
    // 1,500 questions with three levels, sources and a 3-item quiz: far beyond the MVP size of a few hundred.
    final questions = [
      for (var i = 0; i < 1500; i++)
        questionJson(
          'q-$i',
          category: 'c${i % 8}',
          tags: ['tag${i % 40}', 'space'],
          free: i % 3 == 0,
          locked: i % 3 != 0,
          title: 'Зошто нешто $i се случува во природата?',
          quiz: i % 3 == 0 ? threeItemQuiz() : const [],
        ),
    ];
    final json = releaseJson('mk', 1, questions, categories: [for (var c = 0; c < 8; c++) {'id': 'c$c', 'slug': 's$c', 'name': 'Category $c'}]);

    test('decoding, merging, the daily question and building the search index stay well under the budget', () {
      final bytes = bytesOf(json);
      final watch = Stopwatch()..start();
      final release = Release.fromJson(json);
      final library = ContentLibrary('mk', {'mk': release});
      final daily = library.dailyQuestion(DateTime(2026, 12, 10));
      final index = SearchIndex(library.all);
      watch.stop();

      expect(release.questions, hasLength(1500));
      expect(daily, isNotNull);
      expect(index.search('зошто нешто 14').first.question.id, 'q-14');
      expect(bytes.length, lessThan(8 * 1024 * 1024)); // order of magnitude of the download for 1,500 questions
      expect(watch.elapsedMilliseconds, lessThan(2000), reason: 'took ${watch.elapsedMilliseconds} ms');
    });

    test('a search keystroke over 1,500 questions is fast', () {
      final index = SearchIndex(ContentLibrary('mk', {'mk': Release.fromJson(json)}).all);
      final watch = Stopwatch()..start();
      for (final text in ['з', 'зо', 'зош', 'zosto', 'зошто нешто', 'природата']) {
        index.search(text);
      }
      watch.stop();
      expect(watch.elapsedMilliseconds, lessThan(1000), reason: 'took ${watch.elapsedMilliseconds} ms');
    });
  });
}
