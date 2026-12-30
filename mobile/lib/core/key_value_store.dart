/// Minimal synchronous string store (the browser's sessionStorage / localStorage on web, a map in tests).
abstract class KeyValueStore {
  String? read(String key);
  void write(String key, String value);
  void remove(String key);
}

class MemoryKeyValueStore implements KeyValueStore {
  final Map<String, String> _values = {};
  @override
  String? read(String key) => _values[key];
  @override
  void write(String key, String value) => _values[key] = value;
  @override
  void remove(String key) => _values.remove(key);
}
