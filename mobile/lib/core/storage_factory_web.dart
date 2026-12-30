import '../features/learning/activity_repository.dart';
import '../features/learning/release_cache.dart';
import 'images/image_store.dart';
import 'storage_factory.dart';

/// Web is a local test target only (P1, option W0): nothing is persisted.
Future<AppStorage> openPlatformStorage() async =>
    AppStorage(releaseCache: MemoryReleaseCache(), pendingEvents: MemoryPendingEventStore(), imageStore: MemoryImageStore());
