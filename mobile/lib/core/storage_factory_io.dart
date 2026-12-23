import 'package:path_provider/path_provider.dart';

import '../features/learning/activity_repository.dart';
import '../features/learning/release_cache.dart';
import 'storage_factory.dart';

Future<AppStorage> openPlatformStorage() async {
  final dir = await getApplicationSupportDirectory();
  return AppStorage(releaseCache: FileReleaseCache(dir), pendingEvents: FilePendingEventStore(dir));
}
