import '../features/learning/activity_repository.dart';
import '../features/learning/release_cache.dart';
import 'storage_factory_io.dart' if (dart.library.js_interop) 'storage_factory_web.dart' as platform;

/// The two on-device stores that depend on the platform.
class AppStorage {
  const AppStorage({required this.releaseCache, required this.pendingEvents});
  final ReleaseCache releaseCache;
  final PendingEventStore pendingEvents;
}

/// Android/iOS: files in the app support directory. Web (local testing only): memory, lost on reload.
Future<AppStorage> openStorage() => platform.openPlatformStorage();
