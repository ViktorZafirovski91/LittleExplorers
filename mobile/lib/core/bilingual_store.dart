import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// Remembers the parent's on/off choice for the bilingual "Both" view (F03-R4). Device-level, not sensitive and never sent to
/// the server; uses the same storage as the mode and locale stores so no new dependency is needed.
abstract class BilingualStore {
  /// Null until the parent has chosen; the app then treats the view as on.
  Future<bool?> read();
  Future<void> write(bool enabled);
}

class MemoryBilingualStore implements BilingualStore {
  MemoryBilingualStore([this._enabled]);
  bool? _enabled;
  @override
  Future<bool?> read() async => _enabled;
  @override
  Future<void> write(bool enabled) async => _enabled = enabled;
}

class SecureBilingualStore implements BilingualStore {
  SecureBilingualStore([FlutterSecureStorage? storage]) : _storage = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _storage;
  @override
  Future<bool?> read() async => switch (await _storage.read(key: 'bilingual_view')) {
        'on' => true,
        'off' => false,
        _ => null,
      };
  @override
  Future<void> write(bool enabled) => _storage.write(key: 'bilingual_view', value: enabled ? 'on' : 'off');
}
