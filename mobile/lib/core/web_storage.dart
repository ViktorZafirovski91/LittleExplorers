import 'key_value_store.dart';
import 'web_storage_stub.dart' if (dart.library.js_interop) 'web_storage_web.dart' as platform;

/// The browser's sessionStorage (web only; a throwaway memory store elsewhere, so the VM never touches the browser).
KeyValueStore openSessionStorage() => platform.sessionStorage();

/// The browser's localStorage (web only).
KeyValueStore openLocalStorage() => platform.localStorage();
