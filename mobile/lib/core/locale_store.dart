import 'package:flutter_secure_storage/flutter_secure_storage.dart';

/// Remembers the language picked on first launch (F03-R1). Not sensitive; uses the same storage as the mode store
/// so no new dependency is needed.
abstract class LocaleStore {
  Future<String?> read();
  Future<void> write(String languageCode);
}

class MemoryLocaleStore implements LocaleStore {
  MemoryLocaleStore([this._code]);
  String? _code;
  @override
  Future<String?> read() async => _code;
  @override
  Future<void> write(String languageCode) async => _code = languageCode;
}

class SecureLocaleStore implements LocaleStore {
  SecureLocaleStore([FlutterSecureStorage? storage]) : _storage = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _storage;
  @override
  Future<String?> read() => _storage.read(key: 'app_language');
  @override
  Future<void> write(String languageCode) => _storage.write(key: 'app_language', value: languageCode);
}
