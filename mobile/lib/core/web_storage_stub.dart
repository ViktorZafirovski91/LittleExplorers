import 'key_value_store.dart';

KeyValueStore sessionStorage() => MemoryKeyValueStore();
KeyValueStore localStorage() => MemoryKeyValueStore();
