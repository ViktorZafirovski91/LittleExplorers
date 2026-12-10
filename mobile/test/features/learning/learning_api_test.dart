import 'dart:convert';
import 'dart:io';

import 'package:flutter_test/flutter_test.dart';
import 'package:http/http.dart' as http;
import 'package:http/testing.dart';
import 'package:little_explorers/core/api_client.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/activity_repository.dart';

ApiLearningRepository repo(MockClient mock) {
  final tokens = MemoryTokenStore()..write(const Tokens(access: 'a1', refresh: 'r1'));
  return ApiLearningRepository(ApiClient(baseUrl: 'http://test', tokens: tokens, client: mock));
}

const event = {'id': 'e1', 'type': 'quiz_started', 'questionId': 'q', 'language': 'mk', 'occurredAt': '2026-12-10T10:00:00Z'};

void main() {
  test('events go to the profile endpoint as {events: [...]} with the bearer token', () async {
    late http.Request seen;
    final r = repo(MockClient((request) async {
      seen = request;
      return http.Response(jsonEncode({'accepted': 1, 'duplicates': 0}), 200);
    }));
    expect(await r.sendEvents('p1', [event]), SendResult.sent);
    expect(seen.method, 'POST');
    expect(seen.url.path, '/api/v1/learning/profiles/p1/events');
    expect(seen.headers['Authorization'], 'Bearer a1');
    expect(jsonDecode(seen.body), {'events': [event]});
  });

  test('event results: 400 and 404 are dropped for good, server and network trouble are retried', () async {
    Future<SendResult> answer(int status) => repo(MockClient((_) async => http.Response('', status))).sendEvents('p1', [event]);
    expect(await answer(400), SendResult.rejected);
    expect(await answer(404), SendResult.rejected);
    expect(await answer(500), SendResult.retryLater);
    expect(await answer(429), SendResult.retryLater);
    expect(await answer(503), SendResult.retryLater);
    expect(await repo(MockClient((_) async => throw const SocketException('offline'))).sendEvents('p1', [event]), SendResult.retryLater);
    expect(await repo(MockClient((_) async => throw http.ClientException('reset'))).sendEvents('p1', [event]), SendResult.retryLater);
  });

  test('favourites: list, add (204), remove, limit 409 and network errors', () async {
    final calls = <String>[];
    final r = repo(MockClient((request) async {
      calls.add('${request.method} ${request.url.path}');
      if (request.method == 'GET') {
        return http.Response(
            jsonEncode({'items': [{'questionId': 'b', 'addedAt': 'x'}, {'questionId': 'a', 'addedAt': 'y'}]}), 200);
      }
      if (request.url.path.endsWith('/full')) return http.Response('', 409);
      return http.Response('', 204);
    }));
    expect(await r.favorites('p1'), ['b', 'a']);
    await r.addFavorite('p1', 'a');
    await r.removeFavorite('p1', 'a');
    expect(calls, ['GET /api/v1/learning/profiles/p1/favorites', 'PUT /api/v1/learning/profiles/p1/favorites/a', 'DELETE /api/v1/learning/profiles/p1/favorites/a']);

    final full = repo(MockClient((_) async => http.Response('', 409)));
    await expectLater(full.addFavorite('p1', 'a'), throwsA(isA<ApiException>().having((e) => e.failure, 'failure', ApiFailure.limitReached)));
    final offline = repo(MockClient((_) async => throw const SocketException('offline')));
    await expectLater(offline.favorites('p1'), throwsA(isA<ApiException>().having((e) => e.failure, 'failure', ApiFailure.network)));
  });

  test('progress is parsed', () async {
    final r = repo(MockClient((_) async => http.Response(
        jsonEncode({'totals': {'questionsOpened': 1, 'favorites': 2}, 'questions': []}), 200)));
    final p = await r.progress('p1');
    expect(p.totals.questionsOpened, 1);
    expect(p.totals.favorites, 2);
  });

  test('the file store round-trips unsent events and tolerates a damaged file', () async {
    final dir = await Directory.systemTemp.createTemp('events_test');
    addTearDown(() => dir.delete(recursive: true));
    final store = FilePendingEventStore(dir);
    expect(await store.read(), isEmpty);
    await store.write([const PendingEvent('p1', event)]);
    final back = await store.read();
    expect(back.single.profileId, 'p1');
    expect(back.single.id, 'e1');
    await File('${dir.path}/pending_events.json').writeAsString('not json');
    expect(await store.read(), isEmpty);
  });
}
