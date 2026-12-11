import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/bilingual_store.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:material_ui/material_ui.dart';

import '../support/fake_learning.dart';
import '../support/fake_repository.dart';
import '../support/content_fixtures.dart';

/// F03-R4: parent on/off setting for the bilingual view. Behind the parent gate (Settings), stored on the device only.
void main() {
  test('on by default; the choice is stored and restored on the next start', () async {
    final store = MemoryBilingualStore();
    final repo = FakeAccountsRepository(pin: '4821')..signedIn = true;
    final first = SessionController(repo, localeStore: MemoryLocaleStore('en'), bilingualStore: store);
    await first.start();
    expect(first.bilingualEnabled, isTrue);
    await first.setBilingualEnabled(false);
    expect(first.bilingualEnabled, isFalse);
    expect(await store.read(), isFalse);

    final second = SessionController(repo, localeStore: MemoryLocaleStore('en'), bilingualStore: store);
    await second.start();
    expect(second.bilingualEnabled, isFalse);
    await second.setBilingualEnabled(true);
    expect(await store.read(), isTrue);
  });

  testWidgets('Settings (reached through the parent PIN) has the switch and it changes the controller', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821')..signedIn = true;
    final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'));
    await controller.start();
    await tester.pumpWidget(WhyApp(
      controller: controller,
      learning: LearningController(FakeContentRepository()),
      activity: ActivityController(FakeLearningRepository()),
      locale: const Locale('en'),
    ));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('bilingual-setting')), findsNothing); // the PIN dialog comes first
    await tester.enterText(find.byKey(const Key('pin-field')), '4821');
    await tester.tap(find.byKey(const Key('pin-submit')));
    await tester.pumpAndSettle();
    final tile = find.byKey(const Key('bilingual-setting'));
    expect(tester.widget<SwitchListTile>(tile).value, isTrue);
    await tester.tap(tile);
    await tester.pumpAndSettle();
    expect(controller.bilingualEnabled, isFalse);
    expect(tester.widget<SwitchListTile>(tile).value, isFalse);
  });
}
