import 'dart:io';
import 'dart:typed_data';

/// On-device store of image bytes keyed by content hash (ADR-0012). Failures are never fatal: the caller shows the placeholder.
abstract class ImageStore {
  Future<Uint8List?> read(String hash);
  Future<void> write(String hash, Uint8List bytes);

  /// Removes every stored image (sign-out, account deletion): premium art must not outlive the entitlement.
  Future<void> clear();
}

/// Web and tests: a small in-memory LRU. Lost on reload.
class MemoryImageStore implements ImageStore {
  MemoryImageStore({this.maxBytes = 20 * 1024 * 1024});
  final int maxBytes;
  final _entries = <String, Uint8List>{}; // insertion order = least recently used first
  int _total = 0;

  @override
  Future<Uint8List?> read(String hash) async {
    final bytes = _entries.remove(hash);
    if (bytes != null) _entries[hash] = bytes;
    return bytes;
  }

  @override
  Future<void> clear() async {
    _entries.clear();
    _total = 0;
  }

  @override
  Future<void> write(String hash, Uint8List bytes) async {
    if (bytes.length > maxBytes) return;
    final old = _entries.remove(hash);
    if (old != null) _total -= old.length;
    _entries[hash] = bytes;
    _total += bytes.length;
    while (_total > maxBytes && _entries.isNotEmpty) {
      _total -= _entries.remove(_entries.keys.first)!.length;
    }
  }
}

/// Phones: one file per hash in [dir]; least recently used files (by modified time, touched on read) go when the total
/// exceeds [maxBytes].
class FileImageStore implements ImageStore {
  FileImageStore(this.dir, {this.maxBytes = 50 * 1024 * 1024});
  final Directory dir;
  final int maxBytes;

  File _file(String hash) => File('${dir.path}${Platform.pathSeparator}$hash.img');

  @override
  Future<Uint8List?> read(String hash) async {
    try {
      final file = _file(hash);
      if (!await file.exists()) return null;
      final bytes = await file.readAsBytes();
      await file.setLastModified(DateTime.now());
      return bytes;
    } on FileSystemException {
      return null;
    }
  }

  @override
  Future<void> write(String hash, Uint8List bytes) async {
    if (bytes.length > maxBytes) return;
    try {
      await dir.create(recursive: true);
      final target = _file(hash);
      final temp = File('${target.path}.tmp');
      await temp.writeAsBytes(bytes, flush: true);
      await temp.rename(target.path);
      await _evict();
    } on FileSystemException {
      // The cache is best effort.
    }
  }

  @override
  Future<void> clear() async {
    try {
      if (!await dir.exists()) return;
      await for (final e in dir.list()) {
        if (e is! File || !(e.path.endsWith('.img') || e.path.endsWith('.img.tmp'))) continue;
        try {
          await e.delete();
        } on FileSystemException {
          // One locked file must not keep the others on the device.
        }
      }
    } on FileSystemException {
      // Best effort, like the rest of the cache.
    }
  }

  Future<void> _evict() async {
    final files = <(File, FileStat)>[];
    var total = 0;
    await for (final e in dir.list()) {
      if (e is! File || !e.path.endsWith('.img')) continue;
      final stat = await e.stat();
      files.add((e, stat));
      total += stat.size;
    }
    if (total <= maxBytes) return;
    files.sort((a, b) => a.$2.modified.compareTo(b.$2.modified));
    for (final (file, stat) in files) {
      if (total <= maxBytes) break;
      await file.delete();
      total -= stat.size;
    }
  }
}
