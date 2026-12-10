import 'package:flutter/foundation.dart';

import '../accounts/models.dart';
import 'content_repository.dart';
import 'library.dart';
import 'models.dart';

enum LearningStatus { idle, loading, ready, offline, error }

/// State for the browse and read screens. A release is pinned for the running session (ADR-0007): it is loaded once per
/// language and changes only on [load] with `refresh: true` (pull-to-refresh) or on the next app launch.
class LearningController extends ChangeNotifier {
  LearningController(this.repository, {DateTime Function()? now}) : now = now ?? DateTime.now;
  final ContentRepository repository;

  /// Clock for the daily question (replaceable in tests).
  final DateTime Function() now;

  LearningStatus status = LearningStatus.idle;
  ContentLibrary? library;
  /// True when the last pull-to-refresh failed and the old library is still shown.
  bool refreshFailed = false;
  String? _language;
  int _generation = 0;

  /// True while any loaded release is only the public catalog, so premium items stay locked.
  bool get hasLockedItems => library?.all.any((q) => !q.question.hasText) ?? false;

  /// Forgets everything held in memory (sign-out): premium text must not reach the next family.
  void reset() {
    _generation++;
    library = null;
    _language = null;
    refreshFailed = false;
    status = LearningStatus.idle;
    notifyListeners();
  }

  Future<void> load(String language, {required bool signedIn, bool refresh = false}) async {
    if (!refresh && status == LearningStatus.ready && _language == language) return;
    final generation = ++_generation;
    _language = language;
    refreshFailed = false;
    if (!refresh || library == null) {
      status = LearningStatus.loading;
      notifyListeners();
    }
    final releases = <String, Release>{};
    final others = supportedLanguages.where((l) => l != language);
    Future<ContentFailure?> fetch(String l) async {
      try {
        final loaded = await repository.loadRelease(l, signedIn: signedIn, refresh: refresh);
        releases[l] = loaded.release;
        return null;
      } on ContentException catch (e) {
        return e.failure;
      }
    }

    final requestedFailure = fetch(language);
    final otherResults = Future.wait([for (final l in others) fetch(l)]);
    final failure = await requestedFailure;
    if (generation != _generation) return;
    if (failure == null) {
      _publish(language, releases);
      await otherResults;
      if (generation == _generation) _publish(language, releases); // adds questions that only exist in the other language
      return;
    }
    // The learning language has no usable release: everything may still be readable in the fallback language.
    final fallbackFailures = await otherResults;
    if (generation != _generation) return;
    if (releases.isNotEmpty) {
      _publish(language, releases);
    } else if (library != null) {
      refreshFailed = true; // keep showing what we have
      status = LearningStatus.ready;
      notifyListeners();
    } else {
      status = failure == ContentFailure.offline || fallbackFailures.contains(ContentFailure.offline)
          ? LearningStatus.offline
          : LearningStatus.error;
      notifyListeners();
    }
  }

  void _publish(String language, Map<String, Release> releases) {
    library = ContentLibrary(language, Map.of(releases));
    status = LearningStatus.ready;
    notifyListeners();
  }
}
