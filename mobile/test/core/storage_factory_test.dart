import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/storage_factory_web.dart' as web;
import 'package:little_explorers/features/learning/activity_repository.dart';
import 'package:little_explorers/features/learning/release_cache.dart';

void main() {
  // The VM test run resolves the io variant (needs path_provider, a plugin), so the web variant is tested directly.
  test('web storage is memory only: no files, no path_provider', () async {
    final storage = await web.openPlatformStorage();
    expect(storage.releaseCache, isA<MemoryReleaseCache>());
    expect(storage.pendingEvents, isA<MemoryPendingEventStore>());
  });
}
