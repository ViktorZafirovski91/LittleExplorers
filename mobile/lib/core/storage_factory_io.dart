import 'dart:io';

import 'package:path_provider/path_provider.dart';

import '../features/learning/activity_repository.dart';
import '../features/learning/release_cache.dart';
import 'images/image_store.dart';
import 'storage_factory.dart';

Future<AppStorage> openPlatformStorage() async {
  final dir = await getApplicationSupportDirectory();
  return AppStorage(releaseCache: FileReleaseCache(dir), pendingEvents: FilePendingEventStore(dir),
      imageStore: FileImageStore(Directory('${dir.path}/image_cache')));
}
