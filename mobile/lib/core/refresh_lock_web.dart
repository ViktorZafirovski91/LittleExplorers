import 'dart:async';
import 'dart:js_interop';
import 'dart:js_interop_unsafe';

import 'refresh_lock.dart';

/// navigator.locks (Web Locks API): shared by all tabs of the origin, no packages needed.
extension type _LockManager(JSObject _) implements JSObject {
  external JSPromise<JSAny?> request(String name, [JSAny optionsOrCallback, JSFunction callback]);
}

_LockManager? _manager() {
  final nav = globalContext['navigator'];
  if (nav == null || !nav.isA<JSObject>()) return null;
  final locks = (nav as JSObject)['locks'];
  if (locks == null || !locks.isA<JSObject>()) return null;
  return _LockManager(locks as JSObject);
}

RefreshLock createPlatformRefreshLock() => _WebRefreshLock();

TabLocks createPlatformTabLocks() => _WebTabLocks();

class _WebRefreshLock implements RefreshLock {
  @override
  Future<T> synchronized<T>(Future<T> Function() action) async {
    final manager = _manager();
    if (manager == null) return action(); // old browser: in-process single flight only
    final result = Completer<T>();
    final callback = ((JSAny? _) {
      return (() async {
        try {
          result.complete(await action());
        } catch (e, st) {
          result.completeError(e, st);
        }
        return null;
      })().toJS;
    }).toJS;
    await manager.request('le-token-refresh', callback).toDart;
    return result.future;
  }
}

class _WebTabLocks implements TabLocks {
  @override
  Future<bool> claimForLifetime(String name) async {
    final manager = _manager();
    if (manager == null) return true;
    final granted = Completer<bool>();
    final options = JSObject()..['ifAvailable'] = true.toJS;
    final callback = ((JSAny? lock) {
      if (lock == null) {
        granted.complete(false);
        return null;
      }
      granted.complete(true);
      return Completer<void>().future.toJS; // never resolves: held until the tab closes
    }).toJS;
    unawaited(manager.request('le-tab-$name', options, callback).toDart.then((_) {}, onError: (_) {}));
    return granted.future;
  }
}
