import 'package:flutter_secure_storage/flutter_secure_storage.dart';

class Tokens {
  const Tokens({required this.access, required this.refresh});
  final String access;
  final String refresh;
}

/// Where the session tokens live. Production uses the platform keystore.
abstract class TokenStore {
  Future<Tokens?> read();
  Future<void> write(Tokens tokens);
  Future<void> clear();
}

class MemoryTokenStore implements TokenStore {
  Tokens? _tokens;
  @override
  Future<Tokens?> read() async => _tokens;
  @override
  Future<void> write(Tokens tokens) async => _tokens = tokens;
  @override
  Future<void> clear() async => _tokens = null;
}

class SecureTokenStore implements TokenStore {
  SecureTokenStore([FlutterSecureStorage? storage]) : _storage = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _storage;

  @override
  Future<Tokens?> read() async {
    final access = await _storage.read(key: 'access');
    final refresh = await _storage.read(key: 'refresh');
    return access == null || refresh == null ? null : Tokens(access: access, refresh: refresh);
  }

  @override
  Future<void> write(Tokens tokens) async {
    await _storage.write(key: 'access', value: tokens.access);
    await _storage.write(key: 'refresh', value: tokens.refresh);
  }

  @override
  Future<void> clear() async {
    await _storage.delete(key: 'access');
    await _storage.delete(key: 'refresh');
  }
}

/// Remembers which child profile is active so child mode survives an app restart (not sensitive).
abstract class ModeStore {
  Future<String?> readActiveProfile();
  Future<void> writeActiveProfile(String? profileId);
}

class MemoryModeStore implements ModeStore {
  String? _id;
  @override
  Future<String?> readActiveProfile() async => _id;
  @override
  Future<void> writeActiveProfile(String? profileId) async => _id = profileId;
}

class SecureModeStore implements ModeStore {
  SecureModeStore([FlutterSecureStorage? storage]) : _storage = storage ?? const FlutterSecureStorage();
  final FlutterSecureStorage _storage;
  @override
  Future<String?> readActiveProfile() => _storage.read(key: 'active_profile');
  @override
  Future<void> writeActiveProfile(String? profileId) => profileId == null
      ? _storage.delete(key: 'active_profile')
      : _storage.write(key: 'active_profile', value: profileId);
}
