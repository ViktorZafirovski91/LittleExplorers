import 'refresh_lock_io.dart' if (dart.library.js_interop) 'refresh_lock_web.dart' as platform;

/// Serialises token refreshes (ADR-0010: refresh tokens are single use). On web, browser tabs of one profile may hold
/// the same refresh token, so [synchronized] takes a cross-tab lock; whoever gets it second re-reads the rotated tokens
/// from storage (ApiClient does this) instead of sending a dead token.
abstract class RefreshLock {
  Future<T> synchronized<T>(Future<T> Function() action);
}

/// Phones and tests: one process, the in-flight future in ApiClient is enough.
class InProcessRefreshLock implements RefreshLock {
  @override
  Future<T> synchronized<T>(Future<T> Function() action) => action();
}

RefreshLock createRefreshLock() => platform.createPlatformRefreshLock();

/// Which browser tab owns the tokens kept in sessionStorage. sessionStorage is COPIED when a tab is duplicated, so the
/// copy holds the same single-use refresh token. Each tab keeps a lifetime lock named after its tab id; a starting tab
/// that finds its stored id already locked is a duplicate and must start signed out (discard the inherited tokens).
abstract class TabLocks {
  /// True if this tab now owns [name] for its whole lifetime; false if another live tab holds it.
  Future<bool> claimForLifetime(String name);
}

/// Where the tab id lives (sessionStorage on web).
abstract class TabIdStore {
  String? read();
  void write(String id);
}

class TabOwnership {
  TabOwnership(this.locks, this.store, this.newId);
  final TabLocks locks;
  final TabIdStore store;
  final String Function() newId;

  /// True if the tokens in this tab's storage are really this tab's. False: inherited by duplication; clear them.
  Future<bool> ownsStoredSession() async {
    final stored = store.read();
    if (stored != null && await locks.claimForLifetime(stored)) return true;
    final id = newId();
    store.write(id);
    await locks.claimForLifetime(id);
    return stored == null; // no previous marker: a fresh tab, nothing inherited
  }
}

TabLocks createTabLocks() => platform.createPlatformTabLocks();
