import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/dashboard/dashboard_builder.dart';
import 'package:little_explorers/features/dashboard/dashboard_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/activity_models.dart';

import '../../support/fake_learning.dart';

/// F05 M1 controller: stale numbers never sit next to a failure (review finding 1); sign-out clears memory (privacy).
void main() {
  Progress seeded() => Progress(questions: [QuestionProgress(questionId: 'q1', openCount: 1, lastOpenedAt: DateTime.utc(2026, 12, 9))]);

  test('a failed reload drops the earlier numbers', () async {
    final api = FakeLearningRepository();
    api.progressResult = seeded();
    final c = DashboardController(api);
    await c.load(['p1']);
    expect(c.stateOf('p1'), LoadState.ready);
    expect(c.dataOf('p1'), isNotNull);

    api.failure = const ApiException(ApiFailure.network);
    await c.load(['p1']);
    expect(c.stateOf('p1'), LoadState.failed);
    expect(c.dataOf('p1'), isNull);
  });

  test('reset clears every profile and the period', () async {
    final api = FakeLearningRepository();
    api.progressResult = seeded();
    final c = DashboardController(api);
    await c.load(['p1', 'p2']);
    c.period = DashboardPeriod.month;
    c.reset();
    expect(c.dataOf('p1'), isNull);
    expect(c.dataOf('p2'), isNull);
    expect(c.period, DashboardPeriod.week);
  });
}
