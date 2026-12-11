import 'dart:async';
import 'dart:math';

import 'package:flutter/foundation.dart';

import '../accounts/models.dart';
import 'activity_models.dart';
import 'activity_repository.dart';
import 'report_repository.dart';

enum FavoriteOutcome { done, limitReached, failed }

enum LoadState { idle, loading, ready, failed }

/// What a child has done: favourites, progress, and the privacy-safe event queue (F04-R5/R6/R7/R10).
///
/// Events are queued with a client-generated id, kept until the server confirms, and re-sent with the same id, so a retry
/// after a timeout can never count twice. Retries happen on the next event, when the app returns to the foreground and when
/// the progress screen opens (no background timers). Recording an event never notifies listeners: it is safe to call from
/// `dispose`.
class ActivityController extends ChangeNotifier {
  ActivityController(this.repository, {this.reports, PendingEventStore? store, DateTime Function()? now, Random? random})
      : _store = store ?? MemoryPendingEventStore(),
        _now = now ?? DateTime.now,
        _random = random ?? Random.secure();

  final LearningRepository repository;

  /// Reader error reports (F02-R8); when null the question screen shows no report button.
  final ReportRepository? reports;
  final PendingEventStore _store;
  final DateTime Function() _now;
  final Random _random;

  /// Unsent events are capped so a long offline spell cannot grow the file without limit; the oldest go first.
  static const maxPending = 500;
  static const batchSize = 50;

  String? _profileId;
  String? get profileId => _profileId;
  int _generation = 0;

  List<String> favoriteIds = const [];
  LoadState favoritesState = LoadState.idle;
  Progress? progress;
  LoadState progressState = LoadState.idle;

  final List<PendingEvent> _pending = [];
  Future<void>? _loadedStore;
  Future<void>? _inFlight;
  final Set<String> _toggling = {};
  bool _flushAgain = false;

  bool isFavorite(String questionId) => favoriteIds.contains(questionId);
  int get pendingCount => _pending.length;

  /// Selects the active child. Everything shown is per profile, so a change clears favourites and progress from memory.
  void bind(String? profileId) {
    if (profileId == _profileId) return;
    _generation++;
    _profileId = profileId;
    favoriteIds = const [];
    favoritesState = LoadState.idle;
    progress = null;
    progressState = LoadState.idle;
    notifyListeners();
  }

  /// Sign-out: forget in-memory state. Unsent events stay queued (they hold ids only); the server drops them with a 404 if the
  /// profile is gone.
  void reset() => bind(null);

  Future<void> _ensureStoreLoaded() => _loadedStore ??= _store.read().then((events) => _pending.insertAll(0, events));

  // ---- events ------------------------------------------------------------------------------------------------

  String _newId() {
    final bytes = List<int>.generate(16, (_) => _random.nextInt(256));
    bytes[6] = (bytes[6] & 0x0f) | 0x40; // version 4
    bytes[8] = (bytes[8] & 0x3f) | 0x80; // variant 1
    final hex = [for (final b in bytes) b.toRadixString(16).padLeft(2, '0')].join();
    return '${hex.substring(0, 8)}-${hex.substring(8, 12)}-${hex.substring(12, 16)}-${hex.substring(16, 20)}-${hex.substring(20)}';
  }

  void _enqueue(EventType type, String questionId, String language, Map<String, dynamic> extra) {
    final profile = _profileId;
    if (profile == null) return;
    final event = <String, dynamic>{
      'id': _newId(),
      'type': type.wire,
      'questionId': questionId,
      'language': language,
      'occurredAt': _now().toUtc().toIso8601String(),
      ...extra,
    };
    _pending.add(PendingEvent(profile, event));
    if (_pending.length > maxPending) _pending.removeRange(0, _pending.length - maxPending);
    // Fire and forget; failures stay queued. A broken store must not surface as an uncaught async error.
    unawaited(flush().catchError((Object _) {}));
  }

  /// Drops unsent events of deleted profiles ([profileIds]) or of everyone (null), in memory and in the store. Called when
  /// a profile or the account is deleted, so no activity of a deleted child stays on the device.
  Future<void> discardPending({Set<String>? profileIds}) async {
    await _ensureStoreLoaded();
    _pending.removeWhere((e) => profileIds == null || profileIds.contains(e.profileId));
    if (profileIds == null || profileIds.contains(_profileId)) bind(null);
    await _store.write(List.of(_pending));
  }

  /// One per screen visit, when the child leaves or the app goes to the background (LEARNING_API.md).
  void recordQuestionOpened(String questionId, String language, {required bool meaningfullyViewed, String? fromQuestionId}) {
    _enqueue(fromQuestionId == null ? EventType.questionOpened : EventType.relatedQuestionOpened, questionId, language, {
      'meaningfullyViewed': meaningfullyViewed,
      'fromQuestionId': ?fromQuestionId,
    });
  }

  void recordQuizStarted(String questionId, String language) => _enqueue(EventType.quizStarted, questionId, language, const {});

  void recordQuizCompleted(String questionId, String language, {required int correct, required int total}) =>
      _enqueue(EventType.quizCompleted, questionId, language, {'correct': correct, 'total': total});

  /// Sends everything queued, oldest first, in batches of at most 50 per profile. Safe to call at any time.
  Future<void> flush() {
    final running = _inFlight;
    if (running != null) {
      _flushAgain = true; // events queued meanwhile go out in another pass of the same run
      return running;
    }
    return _inFlight = _run().whenComplete(() => _inFlight = null);
  }

  Future<void> _run() async {
    do {
      _flushAgain = false;
      await _ensureStoreLoaded();
      await _flushOnce();
    } while (_flushAgain);
  }

  Future<void> _flushOnce() async {
    var changed = false;
    // Persist first, so events survive a restart even if the app dies mid-send.
    if (_pending.isNotEmpty) await _store.write(List.of(_pending));
    final blocked = <String>{}; // profiles with a failed send in this pass: later batches wait for the next trigger
    while (true) {
      final first = _pending.where((e) => !blocked.contains(e.profileId)).firstOrNull;
      if (first == null) break;
      final batch = _pending.where((e) => e.profileId == first.profileId).take(batchSize).toList();
      var result = await repository.sendEvents(first.profileId, [for (final e in batch) e.json]);
      if (result == SendResult.rejected && batch.length > 1) {
        // One bad event rejects the whole batch; send them singly so the good ones still count.
        final singles = <PendingEvent>[];
        for (final e in batch) {
          final r = await repository.sendEvents(e.profileId, [e.json]);
          if (r != SendResult.retryLater) singles.add(e);
        }
        _pending.removeWhere(singles.contains);
        changed = changed || singles.isNotEmpty;
        if (singles.length < batch.length) blocked.add(first.profileId);
        continue;
      }
      if (result == SendResult.retryLater) {
        blocked.add(first.profileId);
        continue;
      }
      _pending.removeWhere(batch.contains); // sent, or rejected for good
      changed = true;
    }
    if (changed) await _store.write(List.of(_pending));
  }

  // ---- favourites --------------------------------------------------------------------------------------------

  Future<void> loadFavorites() async {
    final profile = _profileId;
    if (profile == null) return;
    final generation = _generation;
    if (favoritesState != LoadState.ready) {
      favoritesState = LoadState.loading;
      notifyListeners();
    }
    try {
      final ids = await repository.favorites(profile);
      if (generation != _generation) return;
      favoriteIds = ids;
      favoritesState = LoadState.ready;
    } on ApiException {
      if (generation != _generation) return;
      favoritesState = favoriteIds.isEmpty ? LoadState.failed : LoadState.ready; // keep what we know
    }
    notifyListeners();
  }

  /// Adds or removes a favourite. The heart flips at once and goes back if the server says no.
  Future<FavoriteOutcome> toggleFavorite(String questionId, String language) async {
    final profile = _profileId;
    if (profile == null || !_toggling.add(questionId)) return FavoriteOutcome.failed; // one change per question at a time
    try {
      return await _toggle(profile, questionId, language);
    } finally {
      _toggling.remove(questionId);
    }
  }

  Future<FavoriteOutcome> _toggle(String profile, String questionId, String language) async {
    final generation = _generation;
    final adding = !isFavorite(questionId);
    final before = favoriteIds;
    favoriteIds = adding ? [questionId, ...before] : [for (final id in before) if (id != questionId) id];
    notifyListeners();
    try {
      if (adding) {
        await repository.addFavorite(profile, questionId);
      } else {
        await repository.removeFavorite(profile, questionId);
      }
    } on ApiException catch (e) {
      if (generation == _generation) {
        favoriteIds = before;
        notifyListeners();
      }
      return e.failure == ApiFailure.limitReached ? FavoriteOutcome.limitReached : FavoriteOutcome.failed;
    }
    if (adding && generation == _generation) _enqueue(EventType.favoriteAdded, questionId, language, const {});
    return FavoriteOutcome.done;
  }

  // ---- progress ----------------------------------------------------------------------------------------------

  /// Sends queued events first so the numbers include what the child just did, then reads the server's aggregates.
  Future<void> loadProgress() async {
    final profile = _profileId;
    if (profile == null) return;
    final generation = _generation;
    progressState = LoadState.loading;
    notifyListeners();
    await flush();
    try {
      final loaded = await repository.progress(profile);
      if (generation != _generation) return;
      progress = loaded;
      progressState = LoadState.ready;
    } on ApiException {
      if (generation != _generation) return;
      progressState = progress == null ? LoadState.failed : LoadState.ready;
    }
    notifyListeners();
  }
}
