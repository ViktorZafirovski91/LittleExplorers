import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/learning/activity_models.dart';
import 'package:little_explorers/features/learning/activity_repository.dart';

/// In-memory stand-in for the Learning API. Mirrors its rules: idempotent events by id, closed event types, a favourites cap.
class FakeLearningRepository implements LearningRepository {
  FakeLearningRepository({this.favoriteLimit = 500});

  int favoriteLimit;
  final List<String> favoriteList = [];

  /// Failure to throw/return on the next calls (set to null to recover).
  ApiException? failure;
  bool sendOffline = false;

  /// Answer every batch like a closed-schema violation (400).
  bool rejectAll = false;

  /// Every accepted event, de-duplicated by id, in arrival order.
  final accepted = <Map<String, dynamic>>[];

  /// Every batch the client attempted, including failed ones (for retry assertions).
  final attempts = <List<Map<String, dynamic>>>[];
  Progress progressResult = const Progress();
  int favoriteCalls = 0;

  static const allowedTypes = {'question_opened', 'related_question_opened', 'quiz_started', 'quiz_completed', 'favorite_added'};
  static const allowedKeys = {'id', 'type', 'questionId', 'language', 'occurredAt', 'fromQuestionId', 'meaningfullyViewed', 'correct', 'total'};

  @override
  Future<List<String>> favorites(String profileId) async {
    if (failure != null) throw failure!;
    return List.of(favoriteList);
  }

  @override
  Future<void> addFavorite(String profileId, String questionId) async {
    favoriteCalls++;
    if (failure != null) throw failure!;
    if (!favoriteList.contains(questionId)) {
      if (favoriteList.length >= favoriteLimit) throw const ApiException(ApiFailure.limitReached);
      favoriteList.insert(0, questionId);
    }
  }

  @override
  Future<void> removeFavorite(String profileId, String questionId) async {
    favoriteCalls++;
    if (failure != null) throw failure!;
    favoriteList.remove(questionId);
  }

  @override
  Future<Progress> progress(String profileId) async {
    if (failure != null) throw failure!;
    return progressResult;
  }

  @override
  Future<SendResult> sendEvents(String profileId, List<Map<String, dynamic>> events) async {
    attempts.add(List.of(events));
    if (sendOffline) return SendResult.retryLater;
    if (rejectAll) return SendResult.rejected;
    final bad = events.any((e) => !allowedTypes.contains(e['type']) || e.keys.any((k) => !allowedKeys.contains(k)));
    if (bad) return SendResult.rejected;
    for (final e in events) {
      if (!accepted.any((a) => a['id'] == e['id'])) accepted.add(e);
    }
    return SendResult.sent;
  }

  List<Map<String, dynamic>> ofType(String type) => [for (final e in accepted) if (e['type'] == type) e];
}
