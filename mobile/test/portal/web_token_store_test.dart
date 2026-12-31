import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/key_value_store.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/core/web_token_store.dart';

void main() {
  test('the refresh token goes to session storage, the access token never does', () async {
    final session = MemoryKeyValueStore();
    final store = WebTokenStore(session);
    expect(await store.read(), isNull);
    await store.write(const Tokens(access: 'ACCESS', refresh: 'REFRESH'));
    final read = await store.read();
    expect(read!.access, 'ACCESS');
    expect(read.refresh, 'REFRESH');
    expect(session.read(WebTokenStore.refreshKey), 'REFRESH');
    expect(session.read('access'), isNull);
  });

  test('after a page reload the session survives through the refresh token with an empty access token', () async {
    final session = MemoryKeyValueStore();
    await WebTokenStore(session).write(const Tokens(access: 'ACCESS', refresh: 'REFRESH'));
    final reloaded = await WebTokenStore(session).read();
    expect(reloaded!.refresh, 'REFRESH');
    expect(reloaded.access, isEmpty);
  });

  test('a refreshed pair replaces the old one', () async {
    final session = MemoryKeyValueStore();
    final store = WebTokenStore(session);
    await store.write(const Tokens(access: 'A1', refresh: 'R1'));
    await store.write(const Tokens(access: 'A2', refresh: 'R2'));
    expect((await store.read())!.access, 'A2');
    expect(session.read(WebTokenStore.refreshKey), 'R2');
  });

  test('clear removes both tokens, so sign-out leaves nothing behind', () async {
    final session = MemoryKeyValueStore();
    final store = WebTokenStore(session);
    await store.write(const Tokens(access: 'A', refresh: 'R'));
    await store.clear();
    expect(await store.read(), isNull);
    expect(session.read(WebTokenStore.refreshKey), isNull);
    expect(await WebTokenStore(session).read(), isNull);
  });

  test('an empty stored refresh token counts as no session', () async {
    final session = MemoryKeyValueStore()..write(WebTokenStore.refreshKey, '');
    expect(await WebTokenStore(session).read(), isNull);
  });

  test('the language choice is kept in the given (local) store', () async {
    final local = MemoryKeyValueStore();
    await WebLocaleStore(local).write('mk');
    expect(await WebLocaleStore(local).read(), 'mk');
  });
}
