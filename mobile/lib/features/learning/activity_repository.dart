import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../core/api_client.dart';
import '../accounts/models.dart';
import 'activity_models.dart';

/// Per-profile favourites, progress and events (Learning API, slice S3). Faked in widget tests.
/// Failures are [ApiException]s: `network`, `limitReached` (409, 500 favourites), `unauthorized`, `unknown`.
abstract class LearningRepository {
  /// Question ids, newest first.
  Future<List<String>> favorites(String profileId);
  Future<void> addFavorite(String profileId, String questionId);
  Future<void> removeFavorite(String profileId, String questionId);
  Future<Progress> progress(String profileId);

  /// Sends 1 to 50 events in one batch. Never throws: the result says whether to keep or drop them.
  Future<SendResult> sendEvents(String profileId, List<Map<String, dynamic>> events);
}

class ApiLearningRepository implements LearningRepository {
  ApiLearningRepository(this._api);
  final ApiClient _api;

  String _base(String profileId) => '/learning/profiles/$profileId';

  Future<ApiResponse> _call(Future<ApiResponse> Function() request) async {
    try {
      return await request();
    } on SocketException {
      throw const ApiException(ApiFailure.network);
    } on http.ClientException {
      throw const ApiException(ApiFailure.network);
    }
  }

  ApiException _fail(ApiResponse r) => switch (r.status) {
        400 => const ApiException(ApiFailure.validation),
        401 => const ApiException(ApiFailure.unauthorized),
        403 => const ApiException(ApiFailure.forbidden),
        409 => const ApiException(ApiFailure.limitReached),
        429 => const ApiException(ApiFailure.rateLimited),
        _ => const ApiException(ApiFailure.unknown),
      };

  @override
  Future<List<String>> favorites(String profileId) async {
    final r = await _call(() => _api.get('${_base(profileId)}/favorites'));
    if (!r.ok || r.body is! Map) throw _fail(r);
    return [for (final i in ((r.body as Map)['items'] as List? ?? const [])) (i as Map)['questionId'] as String];
  }

  @override
  Future<void> addFavorite(String profileId, String questionId) async {
    // PUT with an empty JSON object: the endpoint has no body, the client always sends JSON.
    final r = await _call(() => _api.put('${_base(profileId)}/favorites/$questionId', null));
    if (r.status != 204 && !r.ok) throw _fail(r);
  }

  @override
  Future<void> removeFavorite(String profileId, String questionId) async {
    final r = await _call(() => _api.delete('${_base(profileId)}/favorites/$questionId'));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<Progress> progress(String profileId) async {
    final r = await _call(() => _api.get('${_base(profileId)}/progress'));
    if (!r.ok || r.body is! Map<String, dynamic>) throw _fail(r);
    return Progress.fromJson(r.body! as Map<String, dynamic>);
  }

  @override
  Future<SendResult> sendEvents(String profileId, List<Map<String, dynamic>> events) async {
    try {
      final r = await _api.post('${_base(profileId)}/events', {'events': events});
      if (r.ok) return SendResult.sent;
      // 400: a closed-schema violation; 404: the profile is gone. Neither can succeed later.
      if (r.status == 400 || r.status == 404) return SendResult.rejected;
      return SendResult.retryLater; // 401, 429, 5xx
    } on SocketException {
      return SendResult.retryLater;
    } on http.ClientException {
      return SendResult.retryLater;
    }
  }
}

/// Where unsent events survive an app restart. The file holds ids, types, languages, times and counts only.
abstract class PendingEventStore {
  Future<List<PendingEvent>> read();
  Future<void> write(List<PendingEvent> events);
}

class MemoryPendingEventStore implements PendingEventStore {
  List<PendingEvent> events = [];
  @override
  Future<List<PendingEvent>> read() async => List.of(events);
  @override
  Future<void> write(List<PendingEvent> events) async => this.events = List.of(events);
}

class FilePendingEventStore implements PendingEventStore {
  FilePendingEventStore(this.directory);
  final Directory directory;

  File get _file => File('${directory.path}/pending_events.json');

  @override
  Future<List<PendingEvent>> read() async {
    try {
      if (!await _file.exists()) return [];
      final list = jsonDecode(await _file.readAsString()) as List;
      return [for (final e in list) PendingEvent.fromJson(e as Map<String, dynamic>)];
    } on Object {
      return []; // damaged file: losing a few analytics events is better than failing to start
    }
  }

  @override
  Future<void> write(List<PendingEvent> events) async {
    await directory.create(recursive: true);
    final temp = File('${_file.path}.tmp');
    await temp.writeAsString(jsonEncode([for (final e in events) e.toJson()]));
    await temp.rename(_file.path);
  }
}
