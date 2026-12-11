import 'package:flutter/foundation.dart';

import '../accounts/models.dart';
import '../learning/activity_controller.dart' show LoadState;
import '../learning/activity_models.dart';
import '../learning/activity_repository.dart';
import 'dashboard_builder.dart' show DashboardPeriod;

/// What was fetched for one child. Held in memory only.
class ChildActivity {
  const ChildActivity(this.progress, this.favoriteIds);
  final Progress progress;
  final List<String> favoriteIds;
}

/// State of the parent dashboard (F05, mobile slice M1): one progress + favourites request pair per child profile of the
/// signed-in family, kept in memory for the open screen only. Nothing is stored on the device.
class DashboardController extends ChangeNotifier {
  DashboardController(this.repository, {DateTime Function()? now}) : now = now ?? DateTime.now;
  final LearningRepository repository;

  /// Clock for the period window (replaceable in tests).
  final DateTime Function() now;

  DashboardPeriod _period = DashboardPeriod.week;
  DashboardPeriod get period => _period;
  set period(DashboardPeriod value) {
    if (value == _period) return;
    _period = value;
    notifyListeners();
  }

  final Map<String, ChildActivity> _data = {};
  final Map<String, LoadState> _states = {};
  int _generation = 0;

  LoadState stateOf(String profileId) => _states[profileId] ?? LoadState.idle;
  ChildActivity? dataOf(String profileId) => _data[profileId];

  /// Requests progress and favourites for exactly [profileIds] (the family's own profiles) and forgets any other child.
  Future<void> load(Iterable<String> profileIds) async {
    final ids = profileIds.toList();
    final generation = ++_generation;
    _data.removeWhere((id, _) => !ids.contains(id));
    _states.removeWhere((id, _) => !ids.contains(id));
    for (final id in ids) {
      _states[id] = LoadState.loading;
    }
    notifyListeners();
    await Future.wait([for (final id in ids) _loadChild(id, generation)]);
  }

  Future<void> _loadChild(String id, int generation) async {
    LoadState result;
    ChildActivity? activity;
    try {
      final responses = await Future.wait([repository.progress(id), repository.favorites(id)]);
      activity = ChildActivity(responses[0] as Progress, responses[1] as List<String>);
      result = LoadState.ready;
    } on ApiException {
      result = LoadState.failed; // the card shows a retry; the failure kind adds nothing for the parent here
    }
    if (generation != _generation) return;
    if (activity != null) {
      _data[id] = activity;
    } else {
      _data.remove(id); // never show stale numbers next to a failure
    }
    _states[id] = result;
    notifyListeners();
  }

  /// Sign-out: nothing of this family may stay in memory for the next one.
  void reset() {
    _generation++;
    _data.clear();
    _states.clear();
    _period = DashboardPeriod.week;
    notifyListeners();
  }
}
