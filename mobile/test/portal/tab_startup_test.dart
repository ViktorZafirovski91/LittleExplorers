import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/key_value_store.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/core/refresh_lock.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/core/web_token_store.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:material_ui/material_ui.dart';

import '../support/content_fixtures.dart';
import '../support/fake_learning.dart';
import '../support/fake_repository.dart';

/// Signed in exactly when the (fake) sessionStorage holds a refresh token, like the real repository over WebTokenStore.
class TokenRepo extends FakeAccountsRepository {
  TokenRepo(this.store);
  final WebTokenStore store;
  int serverSignOuts = 0;
  @override
  Future<bool> hasSession() async => await store.read() != null;
  @override
  Future<void> signOut() async {
    serverSignOuts++;
    await store.clear();
  }
}

class FakeLocks implements TabLocks {
  final held = <String>{};
  void release(String name) => held.remove(name);
  @override
  Future<bool> claimForLifetime(String name) async => held.add(name);
}

/// Mirrors main(): claim the tab, then build the store and start the portal on [route].
Future<(SessionController, TokenRepo)> startTab(WidgetTester tester, KeyValueStore session, FakeLocks locks, {String route = '/'}) async {
  tester.view.physicalSize = const Size(1280, 800);
  tester.view.devicePixelRatio = 1;
  tester.platformDispatcher.defaultRouteNameTestValue = route;
  addTearDown(() {
    tester.view.resetPhysicalSize();
    tester.view.resetDevicePixelRatio();
    tester.platformDispatcher.clearDefaultRouteNameTestValue();
  });
  var n = 0;
  await claimTabOrDiscardSession(TabOwnership(locks, SessionTabIdStore(session), () => 'tab${++n}${session.hashCode}'), session);
  final repo = TokenRepo(WebTokenStore(session));
  final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'), skipLanguagePicker: true, deviceLocale: 'en');
  await controller.start();
  await tester.pumpWidget(const SizedBox());
  await tester.pumpWidget(WhyApp(controller: controller, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository()), portal: true));
  await tester.pumpAndSettle();
  return (controller, repo);
}

MemoryKeyValueStore _copyOf(MemoryKeyValueStore s, Iterable<String> keys) {
  final c = MemoryKeyValueStore();
  for (final k in keys) {
    final v = s.read(k);
    if (v != null) c.write(k, v);
  }
  return c;
}

void main() {
  const keys = [WebTokenStore.refreshKey, SessionTabIdStore.key];

  testWidgets('a fresh tab keeps its session after a reload', (tester) async {
    final session = MemoryKeyValueStore();
    final locks = FakeLocks();
    await WebTokenStore(session).write(const Tokens(access: 'A', refresh: 'R1'));
    final (first, _) = await startTab(tester, session, locks);
    expect(first.mode, SessionMode.parent);
    // reload: same sessionStorage, the old page's lock is released
    locks.held.clear();
    final (second, _) = await startTab(tester, session, locks);
    expect(second.mode, SessionMode.parent);
    expect(session.read(WebTokenStore.refreshKey), 'R1');
  });

  testWidgets('a duplicated tab starts signed out; its inherited token is cleared locally, with no server call', (tester) async {
    final original = MemoryKeyValueStore();
    final locks = FakeLocks();
    await WebTokenStore(original).write(const Tokens(access: 'A', refresh: 'R1'));
    final (orig, origRepo) = await startTab(tester, original, locks);
    expect(orig.mode, SessionMode.parent);
    final copy = _copyOf(original, keys); // the browser copies sessionStorage into the new tab
    final (dup, dupRepo) = await startTab(tester, copy, locks);
    expect(dup.mode, SessionMode.signedOut);
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
    expect(copy.read(WebTokenStore.refreshKey), isNull);
    expect(dupRepo.serverSignOuts, 0); // never revoked on the server
    expect(origRepo.serverSignOuts, 0);
    expect(original.read(WebTokenStore.refreshKey), 'R1'); // the original tab keeps its session
  });

  testWidgets('landing deep links work in a fresh and in a duplicated tab', (tester) async {
    for (final duplicated in [false, true]) {
      final session = MemoryKeyValueStore();
      final locks = FakeLocks();
      if (duplicated) {
        final orig = MemoryKeyValueStore();
        await WebTokenStore(orig).write(const Tokens(access: 'A', refresh: 'R1'));
        await startTab(tester, orig, locks);
        for (final k in keys) {
          final v = orig.read(k);
          if (v != null) session.write(k, v);
        }
      }
      final (c, _) = await startTab(tester, session, locks, route: '/confirm-email?userId=u1&token=good');
      expect(find.byKey(const Key('confirm-done')), findsOneWidget, reason: 'confirm-email, duplicated=$duplicated');
      expect(c.mode, SessionMode.signedOut);
      final (_, _) = await startTab(tester, MemoryKeyValueStore(), FakeLocks(), route: '/reset-password?email=a%40b.c&token=t');
      expect(find.byKey(const Key('reset-password')), findsOneWidget, reason: 'reset-password');
    }
  });
}
