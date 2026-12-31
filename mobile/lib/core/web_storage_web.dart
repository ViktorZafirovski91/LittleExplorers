import 'dart:js_interop';

import 'key_value_store.dart';

// dart:js_interop only: no extra package. A blocked storage (private mode, policy) degrades to memory instead of crashing.
@JS('sessionStorage')
external _Storage? get _session;
@JS('localStorage')
external _Storage? get _local;

extension type _Storage._(JSObject _) implements JSObject {
  external JSString? getItem(String key);
  external void setItem(String key, String value);
  external void removeItem(String key);
}

class _BrowserStore implements KeyValueStore {
  _BrowserStore(this._storage);
  final _Storage? _storage;
  final _fallback = MemoryKeyValueStore();

  @override
  String? read(String key) {
    try {
      return _storage?.getItem(key)?.toDart ?? _fallback.read(key);
    } on Object {
      return _fallback.read(key);
    }
  }

  @override
  void write(String key, String value) {
    _fallback.write(key, value);
    try {
      _storage?.setItem(key, value);
    } on Object {
      // quota or blocked storage: the memory copy still serves this tab
    }
  }

  @override
  void remove(String key) {
    _fallback.remove(key);
    try {
      _storage?.removeItem(key);
    } on Object {
      // nothing to do
    }
  }
}

KeyValueStore sessionStorage() {
  try {
    return _BrowserStore(_session);
  } on Object {
    return MemoryKeyValueStore(); // accessing window.sessionStorage can throw when storage is blocked
  }
}

KeyValueStore localStorage() {
  try {
    return _BrowserStore(_local);
  } on Object {
    return MemoryKeyValueStore();
  }
}
