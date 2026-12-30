import 'key_value_store.dart';
import 'locale_store.dart';
import 'token_store.dart';

/// Web token store (ADR-0014 Q3a). The access token lives in memory only; the refresh token lives in sessionStorage
/// (the same trade-off as the CMS `SessionService`): it survives a reload of the tab, is gone when the tab closes, and is
/// cleared on sign-out. flutter_secure_storage is not used on web (its encryption key sits next to the data).
/// After a reload there is no access token: [read] then returns an empty one, so the first call gets a 401 and the API
/// client refreshes it from the stored refresh token.
class WebTokenStore implements TokenStore {
  WebTokenStore(this._session);
  final KeyValueStore _session;
  static const refreshKey = 'le_refresh';
  String? _access;

  @override
  Future<Tokens?> read() async {
    final refresh = _session.read(refreshKey);
    if (refresh == null || refresh.isEmpty) return null;
    return Tokens(access: _access ?? '', refresh: refresh);
  }

  @override
  Future<void> write(Tokens tokens) async {
    _access = tokens.access;
    _session.write(refreshKey, tokens.refresh);
  }

  @override
  Future<void> clear() async {
    _access = null;
    _session.remove(refreshKey);
  }
}

/// App language on web: not sensitive, kept in localStorage so the choice survives closing the tab.
class WebLocaleStore implements LocaleStore {
  WebLocaleStore(this._local);
  final KeyValueStore _local;
  @override
  Future<String?> read() async => _local.read('le_language');
  @override
  Future<void> write(String languageCode) async => _local.write('le_language', languageCode);
}
