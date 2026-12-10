import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:material_ui/material_ui.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/language/language_ui.dart';
import 'package:little_explorers/features/language/locale_resolution.dart';
import 'package:little_explorers/l10n/app_localizations.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';

import '../support/content_fixtures.dart';
import '../support/fake_repository.dart';
import '../support/fake_learning.dart';

Future<SessionController> launch(WidgetTester tester, {String? device, LocaleStore? store, FakeAccountsRepository? repo}) async {
  final controller = SessionController(repo ?? FakeAccountsRepository(), localeStore: store, deviceLocale: device);
  await controller.start();
  await tester.pumpWidget(WhyApp(controller: controller, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository())));
  await tester.pumpAndSettle();
  return controller;
}

void main() {
  group('F03-R3 locale resolution', () {
    test('profile learning language wins, then app language, then device, then English', () {
      expect(resolveLanguage(learning: 'mk', app: 'en', device: 'en'), 'mk');
      expect(resolveLanguage(app: 'mk', device: 'en'), 'mk');
      expect(resolveLanguage(device: 'mk-MK'), 'mk');
      expect(resolveLanguage(), 'en');
    });

    test('unsupported tags are skipped, not passed through', () {
      expect(resolveLanguage(learning: 'sq', app: 'de', device: 'fr_FR'), 'en');
      expect(resolveLanguage(learning: 'sq', device: 'MK'), 'mk');
      expect(matchSupportedLanguage('mk_MK'), 'mk');
      expect(matchSupportedLanguage(''), isNull);
    });
  });

  group('F03-R6 content language choice', () {
    test('uses the requested language when approved', () {
      final c = chooseContentLanguage(requested: 'en', approved: ['mk', 'en'])!;
      expect((c.language, c.isFallback), ('en', false));
    });

    test('falls back to the available language and flags it', () {
      final c = chooseContentLanguage(requested: 'en', approved: ['mk'])!;
      expect((c.language, c.isFallback), ('mk', true));
    });

    test('returns null when nothing is approved (never invents text)', () {
      expect(chooseContentLanguage(requested: 'en', approved: const []), isNull);
    });
  });

  testWidgets('first launch with an MK device shows the picker pre-selected to Macedonian, in native names', (tester) async {
    final store = MemoryLocaleStore();
    final controller = await launch(tester, device: 'mk-MK', store: store);
    expect(find.byKey(const Key('language-continue')), findsOneWidget);
    expect(find.text('Македонски'), findsOneWidget);
    expect(find.text('English'), findsOneWidget);
    expect(tester.widget<RadioListTile<String>>(find.byKey(const Key('lang-mk'))).value, 'mk');
    expect(find.text('Избери јазик'), findsOneWidget); // pre-selected locale drives the picker's own language

    await tester.tap(find.byKey(const Key('lang-en')));
    await tester.pump();
    await tester.tap(find.byKey(const Key('language-continue')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
    expect(find.text('Ask why. Find out because.'), findsOneWidget);
    expect(await store.read(), 'en');
    expect(controller.uiLanguage, 'en');
  });

  testWidgets('an unsupported device locale pre-selects English', (tester) async {
    await launch(tester, device: 'de-DE');
    expect(find.text('Choose your language'), findsOneWidget);
  });

  testWidgets('the picker is skipped once a language is stored', (tester) async {
    await launch(tester, store: MemoryLocaleStore('mk'));
    expect(find.byKey(const Key('language-continue')), findsNothing);
    expect(find.text('Прашувај зошто. Дознај затоа што.'), findsOneWidget);
  });

  testWidgets('the language can be changed later from the sign-in screen', (tester) async {
    final store = MemoryLocaleStore('en');
    await launch(tester, store: store);
    await tester.tap(find.byKey(const Key('login-language')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('pick-lang-mk')));
    await tester.pumpAndSettle();
    expect(find.text('Прашувај зошто. Дознај затоа што.'), findsOneWidget);
    expect(await store.read(), 'mk');
  });

  testWidgets('new profiles default to the chosen language for both app and learning language (F03-R2)', (tester) async {
    final repo = FakeAccountsRepository(signedIn: true);
    await launch(tester, store: MemoryLocaleStore('mk'), repo: repo);
    await tester.tap(find.byKey(const Key('add-profile')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('profile-name')), 'Ana');
    await tester.tap(find.byKey(const Key('profile-save')));
    await tester.pumpAndSettle();
    expect(repo.profiles.single.appLanguage, 'mk');
    expect(repo.profiles.single.learningLanguage, 'mk');
  });

  test('content language follows the active profile, not the device (F03-R3, F03-AC2)', () async {
    final repo = FakeAccountsRepository(signedIn: true);
    final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'), deviceLocale: 'en');
    await controller.start();
    expect(controller.contentLanguage, 'en');
    await controller.saveProfile(
        const ProfileDraft(displayName: 'Ana', avatar: 'fox', ageBand: '5-7', appLanguage: 'en', learningLanguage: 'mk'));
    await controller.saveProfile(
        const ProfileDraft(displayName: 'Bo', avatar: 'owl', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'en'));
    controller.pinEnsured = true;
    controller.enterChildMode(controller.profiles.first);
    expect((controller.uiLanguage, controller.contentLanguage), ('en', 'mk'));
    controller.enterChildMode(controller.profiles.last);
    expect((controller.uiLanguage, controller.contentLanguage), ('mk', 'en'));
  });

  testWidgets('settings shows and changes the app language', (tester) async {
    final store = MemoryLocaleStore('en');
    await launch(tester, store: store, repo: FakeAccountsRepository(signedIn: true, pin: '1234'));
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('pin-field')), '1234');
    await tester.tap(find.byKey(const Key('pin-submit')));
    await tester.pumpAndSettle();
    expect(find.descendant(of: find.byKey(const Key('change-language')), matching: find.text('English')), findsOneWidget);
    await tester.tap(find.byKey(const Key('change-language')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('pick-lang-mk')));
    await tester.pumpAndSettle();
    expect(find.text('Јазик на апликацијата'), findsOneWidget);
    expect(await store.read(), 'mk');
  });

  testWidgets('the fallback label is localised (F03-R6)', (tester) async {
    for (final (code, text) in [('mk', 'Уште не е на твојот јазик'), ('en', 'Not in your language yet')]) {
      await tester.pumpWidget(MaterialApp(
        locale: Locale(code),
        localizationsDelegates: [AppLocalizations.delegate, ...GlobalMaterialLocalizations.delegates],
        supportedLocales: AppLocalizations.supportedLocales,
        home: const Scaffold(body: NotInYourLanguageLabel()),
      ));
      await tester.pumpAndSettle();
      expect(find.text(text), findsOneWidget);
    }
  });
}
