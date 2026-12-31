import 'package:flutter/services.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:material_ui/material_ui.dart';
import 'package:little_explorers/features/accounts/auth_screens.dart';
import 'package:little_explorers/l10n/app_localizations.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/core/token_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';

import '../support/content_fixtures.dart';
import '../support/fake_repository.dart';
import '../support/fake_learning.dart';

Future<void> pump(WidgetTester tester, FakeAccountsRepository repo, {Locale locale = const Locale('en')}) async {
  final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'));
  await controller.start();
  await tester.pumpWidget(WhyApp(controller: controller, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository()), locale: locale));
  await tester.pumpAndSettle();
}

Future<void> signIn(WidgetTester tester, {String password = 'Correct-Horse-9'}) async {
  await tester.enterText(find.byKey(const Key('login-email')), 'parent@example.test');
  await tester.enterText(find.byKey(const Key('login-password')), password);
  await tester.tap(find.byKey(const Key('login-submit')));
  await tester.pumpAndSettle();
}

const sunny = ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'mk');

Future<void> addProfile(WidgetTester tester, String name) async {
  await tester.tap(find.byKey(const Key('add-profile')));
  await tester.pumpAndSettle();
  await tester.enterText(find.byKey(const Key('profile-name')), name);
  await tester.tap(find.byKey(const Key('profile-save')));
  await tester.pumpAndSettle();
}

Future<void> enterPin(WidgetTester tester, String pin) async {
  await tester.enterText(find.byKey(const Key('pin-field')), pin);
  await tester.tap(find.byKey(const Key('pin-submit')));
  await tester.pumpAndSettle();
}

String passwordText(WidgetTester tester, String key) =>
    tester.widget<TextField>(find.byKey(Key(key), skipOffstage: false)).controller!.text;

void main() {
  // Review follow-up: clearing the password must not stop password managers from saving it.
  group('autofill completion', () {
    final calls = <MethodCall>[];

    Future<void> mountLogin(WidgetTester tester) async {
      calls.clear();
      tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.textInput, (call) async {
        calls.add(call);
        return null;
      });
      addTearDown(() => tester.binding.defaultBinaryMessenger.setMockMethodCallHandler(SystemChannels.textInput, null));
      final controller = SessionController(FakeAccountsRepository(), localeStore: MemoryLocaleStore('en'));
      await controller.start();
      await tester.pumpWidget(MaterialApp(
        locale: const Locale('en'),
        localizationsDelegates: [AppLocalizations.delegate, ...GlobalMaterialLocalizations.delegates],
        supportedLocales: AppLocalizations.supportedLocales,
        home: LoginScreen(controller: controller),
      ));
    }

    List<bool?> finishes() =>
        calls.where((c) => c.method == 'TextInput.finishAutofillContext').map((c) => c.arguments as bool?).toList();

    testWidgets('a successful sign-in finishes the autofill context with shouldSave true, then clears the password', (tester) async {
      await mountLogin(tester);
      await signIn(tester);
      expect(finishes(), [true], reason: calls.map((c) => c.method).join(','));
      expect(passwordText(tester, 'login-password'), isEmpty);
    });

    testWidgets('a failed sign-in finishes the autofill context with shouldSave false and keeps the password', (tester) async {
      await mountLogin(tester);
      await signIn(tester, password: 'nope-nope-nope');
      expect(finishes(), [false]);
      expect(passwordText(tester, 'login-password'), 'nope-nope-nope');
    });
  });

  // QA D10: the portal's semantics inputs kept the typed password after sign-in.
  testWidgets('the password field is emptied after a successful sign-in even if the screen stays mounted', (tester) async {
    final controller = SessionController(FakeAccountsRepository(), localeStore: MemoryLocaleStore('en'));
    await controller.start();
    await tester.pumpWidget(MaterialApp(
      locale: const Locale('en'),
      localizationsDelegates: [AppLocalizations.delegate, ...GlobalMaterialLocalizations.delegates],
      supportedLocales: AppLocalizations.supportedLocales,
      home: LoginScreen(controller: controller),
    ));
    await signIn(tester);
    expect(controller.mode, SessionMode.parent);
    expect(passwordText(tester, 'login-password'), isEmpty);
    expect(find.text('parent@example.test'), findsOneWidget, reason: 'only the secret is cleared');
  });

  testWidgets('a failed sign-in keeps the password so it can be corrected; opening another route clears it', (tester) async {
    await pump(tester, FakeAccountsRepository());
    await signIn(tester, password: 'nope-nope-nope');
    expect(passwordText(tester, 'login-password'), 'nope-nope-nope');
    await tester.tap(find.byKey(const Key('forgot-password')));
    await tester.pumpAndSettle();
    expect(passwordText(tester, 'login-password'), isEmpty, reason: 'the sign-in route is covered by another route');
    expect(find.byKey(const Key('forgot-submit')), findsOneWidget);
  });

  testWidgets('the registration and reset password fields are cleared when their route is covered', (tester) async {
    await pump(tester, FakeAccountsRepository());
    await tester.tap(find.text('Create account'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('reg-password')), 'Correct-Horse-9');
    Navigator.of(tester.element(find.byKey(const Key('reg-password')))).push(MaterialPageRoute<void>(builder: (_) => const Scaffold(body: Text('other'))));
    await tester.pumpAndSettle();
    expect(passwordText(tester, 'reg-password'), isEmpty);
  });

  testWidgets('shows the localised tagline in English and Macedonian', (tester) async {
    await pump(tester, FakeAccountsRepository());
    expect(find.text('Ask why. Find out because.'), findsOneWidget);
    await pump(tester, FakeAccountsRepository(), locale: const Locale('mk'));
    expect(find.text('Прашувај зошто. Дознај затоа што.'), findsOneWidget);
  });

  testWidgets('wrong password shows an error and stays on the sign-in screen', (tester) async {
    await pump(tester, FakeAccountsRepository());
    await signIn(tester, password: 'nope');
    expect(find.textContaining('Sign-in failed'), findsOneWidget);
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
  });

  testWidgets('register requires the consent checkbox, then asks for the email confirmation', (tester) async {
    final repo = FakeAccountsRepository();
    await pump(tester, repo);
    await tester.tap(find.text('Create account'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('reg-email')), 'parent@example.test');
    await tester.enterText(find.byKey(const Key('reg-password')), 'Correct-Horse-9');
    await tester.tap(find.byKey(const Key('reg-submit')));
    await tester.pumpAndSettle();
    expect(find.text('Please accept the terms to continue.'), findsOneWidget);
    expect(repo.registered, isEmpty);

    await tester.tap(find.byKey(const Key('reg-terms')));
    await tester.tap(find.byKey(const Key('reg-submit')));
    await tester.pumpAndSettle();
    expect(repo.registered, ['parent@example.test|2026-12']);
    expect(find.byKey(const Key('confirm-code')), findsOneWidget);
  });

  testWidgets('parent signs in, creates a profile and sees it in the list', (tester) async {
    await pump(tester, FakeAccountsRepository());
    await signIn(tester);
    expect(find.text('No child profiles yet. Add the first one.'), findsOneWidget);
    await addProfile(tester, 'Sunny');
    expect(find.byKey(const Key('profile-Sunny')), findsOneWidget);
  });

  testWidgets('shows the limit message when the plan limit is reached', (tester) async {
    await pump(tester, FakeAccountsRepository(profileLimit: 1));
    await signIn(tester);
    await addProfile(tester, 'One');
    await addProfile(tester, 'Two');
    expect(find.text('Your plan has reached its limit of child profiles.'), findsOneWidget);
    expect(find.byKey(const Key('profile-Two')), findsNothing);
  });

  testWidgets('empty nickname is rejected on the form', (tester) async {
    final repo = FakeAccountsRepository();
    await pump(tester, repo);
    await signIn(tester);
    await addProfile(tester, '   ');
    expect(find.text('This field is required.'), findsOneWidget);
    expect(repo.profiles, isEmpty);
  });

  testWidgets('the profile form offers no real-name, birth date, photo or location fields', (tester) async {
    await pump(tester, FakeAccountsRepository());
    await signIn(tester);
    await tester.tap(find.byKey(const Key('add-profile')));
    await tester.pumpAndSettle();
    expect(find.byType(TextFormField), findsOneWidget); // nickname only
    for (final word in ['birth', 'photo', 'location', 'Last name', 'Full name']) {
      expect(find.textContaining(word, findRichText: true), findsNothing);
    }
  });

  testWidgets('switching to a child needs no password; leaving needs the right PIN', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821')..profiles.add(sunny); // adding needs the PIN (D7); not what this test is about
    await pump(tester, repo);
    await signIn(tester);

    await tester.tap(find.byKey(const Key('profile-Sunny')));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821'); // first time in this run: the PIN is verified up front
    expect(find.text('Hello, Sunny!'), findsOneWidget);

    await tester.tap(find.byKey(const Key('exit-child-mode')));
    await tester.pumpAndSettle();
    await enterPin(tester, '0000');
    expect(find.text('Wrong PIN.'), findsOneWidget);
    expect(find.text('Hello, Sunny!'), findsOneWidget); // still in child mode

    await enterPin(tester, '4821');
    expect(find.text('Who is playing?'), findsOneWidget);
  });

  testWidgets('cancelling the parent gate keeps the child in child mode', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821')..profiles.add(sunny); // adding needs the PIN (D7); not what this test is about
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byKey(const Key('profile-Sunny')));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821');
    await tester.tap(find.byKey(const Key('exit-child-mode')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('pin-cancel')));
    await tester.pumpAndSettle();
    expect(find.text('Hello, Sunny!'), findsOneWidget);
  });

  testWidgets('the gate offers to create a PIN when none exists, then lets the parent through', (tester) async {
    final repo = FakeAccountsRepository();
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    await enterPin(tester, '1234'); // server says "not set" -> switches to create mode
    expect(find.text('Create a 4-digit parent PIN'), findsOneWidget);
    await enterPin(tester, '1234');
    expect(repo.pin, '1234');
    expect(find.text('Change PIN'), findsOneWidget); // settings screen reached
  });

  testWidgets('a PIN that is not 4 digits is refused before calling the server', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821');
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    await enterPin(tester, '12');
    expect(find.text('The PIN must be 4 digits.'), findsOneWidget);
    expect(repo.wrongPinCount, 0);
  });

  testWidgets('locked PIN shows the too-many-tries message', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821')..wrongPinCount = 5;
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821');
    expect(find.textContaining('Too many tries'), findsOneWidget);
  });

  testWidgets('account deletion needs the password and returns to sign-in', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821');
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821');
    await tester.tap(find.byKey(const Key('delete-account')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('delete-password')), 'wrong');
    await tester.tap(find.byKey(const Key('delete-account-confirm')));
    await tester.pumpAndSettle();
    expect(repo.deleted, isFalse);
    expect(find.text('Incorrect password.'), findsOneWidget);

    await tester.tap(find.byKey(const Key('delete-account')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('delete-password')), 'Correct-Horse-9');
    await tester.tap(find.byKey(const Key('delete-account-confirm')));
    await tester.pumpAndSettle();
    expect(repo.deleted, isTrue);
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
  });

  testWidgets('a child cannot create a PIN from child mode to get out (no PIN set)', (tester) async {
    final repo = FakeAccountsRepository();
    final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'));
    repo.signedIn = true;
    repo.profiles.add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'mk'));
    await controller.start();
    controller.pinEnsured = true; // simulate a legacy/edge state: child mode but the server has no PIN
    controller.enterChildMode(controller.profiles.first);
    await tester.pumpWidget(WhyApp(controller: controller, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository()), locale: const Locale('en')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('exit-child-mode')));
    await tester.pumpAndSettle();
    await enterPin(tester, '1234');
    expect(find.text('Create a 4-digit parent PIN'), findsNothing);
    expect(repo.pin, isNull);
    expect(find.byKey(const Key('pin-field')), findsOneWidget); // still gated
  });

  testWidgets('entering child mode first makes the parent create a PIN if none exists', (tester) async {
    final repo = FakeAccountsRepository();
    await pump(tester, repo);
    await signIn(tester);
    await addProfile(tester, 'Sunny');
    await tester.tap(find.byKey(const Key('profile-Sunny')));
    await tester.pumpAndSettle();
    await enterPin(tester, '1234'); // not set -> create mode
    await enterPin(tester, '1234');
    expect(repo.pin, '1234');
    expect(find.text('Hello, Sunny!'), findsOneWidget);
  });

  testWidgets('child mode survives an app restart', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821', signedIn: true);
    repo.profiles.add(const ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'mk'));
    final store = MemoryModeStore();
    final first = SessionController(repo, modeStore: store, localeStore: MemoryLocaleStore('en'));
    await first.start();
    first.pinEnsured = true;
    first.enterChildMode(first.profiles.first);

    final restarted = SessionController(repo, modeStore: store, localeStore: MemoryLocaleStore('en')); // new process, same storage
    await restarted.start();
    await tester.pumpWidget(WhyApp(controller: restarted, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository()), locale: const Locale('en')));
    await tester.pumpAndSettle();
    expect(find.text('Hello, Sunny!'), findsOneWidget);
    expect(find.text('Who is playing?'), findsNothing);
  });

  testWidgets('an expired session returns to sign-in', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821');
    final controller = SessionController(repo, localeStore: MemoryLocaleStore('en'));
    await controller.start();
    await tester.pumpWidget(WhyApp(controller: controller, learning: LearningController(FakeContentRepository()), activity: ActivityController(FakeLearningRepository()), locale: const Locale('en')));
    await signIn(tester);
    controller.handleUnauthorized();
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
  });

  testWidgets('profiles can be edited and deleted', (tester) async {
    final repo = FakeAccountsRepository();
    await pump(tester, repo);
    await signIn(tester);
    await addProfile(tester, 'Sunny');
    await tester.tap(find.byIcon(Icons.edit));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('profile-name')), 'Moon');
    await tester.tap(find.byKey(const Key('profile-save')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('profile-Moon')), findsOneWidget);

    await tester.tap(find.byIcon(Icons.edit));
    await tester.pumpAndSettle();
    await tester.tap(find.byIcon(Icons.delete));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('confirm-delete-profile')));
    await tester.pumpAndSettle();
    expect(repo.profiles, isEmpty);
  });

  // QA D7, decided 2026-12-30 (DP-F01-D6-D7, option A): with a parent PIN set, add / edit (incl. age band) / delete of a profile
  // need the parent gate. Once verified in a session it does not repeat (pinEnsured). With no PIN set nothing is asked.
  testWidgets('D7: with a PIN set, adding a profile asks for the PIN: wrong PIN blocks, cancel blocks, correct PIN opens the form', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821')..profiles.add(sunny);
    await pump(tester, repo);
    await signIn(tester);

    await tester.tap(find.byKey(const Key('add-profile')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('pin-field')), findsOneWidget);
    await enterPin(tester, '0000');
    expect(find.text('Wrong PIN.'), findsOneWidget);
    expect(find.byKey(const Key('profile-name')), findsNothing, reason: 'blocked on a wrong PIN');
    await tester.tap(find.byKey(const Key('pin-cancel')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('profile-name')), findsNothing, reason: 'blocked on cancel');

    await tester.tap(find.byKey(const Key('add-profile')));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821');
    expect(find.byKey(const Key('profile-name')), findsOneWidget, reason: 'allowed on the correct PIN');
    await tester.enterText(find.byKey(const Key('profile-name')), 'Moon');
    await tester.tap(find.byKey(const Key('profile-save')));
    await tester.pumpAndSettle();
    expect(repo.profiles, hasLength(2));

    // Verified once in this session: edit and delete do not ask again.
    await tester.tap(find.byIcon(Icons.edit).first);
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('pin-field')), findsNothing);
    expect(find.byKey(const Key('profile-name')), findsOneWidget);
  });

  testWidgets('D7: with a PIN set, edit and delete are blocked on a wrong PIN and allowed on the correct one', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821')..profiles.add(sunny);
    await pump(tester, repo);
    await signIn(tester);

    await tester.tap(find.byIcon(Icons.edit)); // edit (age band is editable here)
    await tester.pumpAndSettle();
    await enterPin(tester, '0000');
    expect(find.text('Wrong PIN.'), findsOneWidget);
    expect(find.byKey(const Key('profile-name')), findsNothing);
    await tester.tap(find.byKey(const Key('pin-cancel')));
    await tester.pumpAndSettle();

    await tester.tap(find.byIcon(Icons.edit));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821');
    expect(find.byKey(const Key('profile-name')), findsOneWidget);
    await tester.tap(find.byIcon(Icons.delete)); // already verified in this session: only the confirm dialog
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('pin-field')), findsNothing);
    await tester.tap(find.byKey(const Key('confirm-delete-profile')));
    await tester.pumpAndSettle();
    expect(repo.profiles, isEmpty);
  });

  testWidgets('D7: delete asks for the PIN when it was not verified yet (PIN set after the form was opened)', (tester) async {
    final repo = FakeAccountsRepository()..profiles.add(sunny); // no PIN: edit opens without a gate
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byIcon(Icons.edit));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('pin-field')), findsNothing);
    repo.pin = '4821'; // e.g. set on another device meanwhile
    await tester.tap(find.byIcon(Icons.delete));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('pin-field')), findsOneWidget);
    await enterPin(tester, '0000');
    expect(repo.profiles, hasLength(1));
    await tester.tap(find.byKey(const Key('pin-cancel')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('confirm-delete-profile')), findsNothing);
    expect(repo.profiles, hasLength(1));
  });

  testWidgets('settings: change PIN and sign out', (tester) async {
    final repo = FakeAccountsRepository(pin: '4821');
    await pump(tester, repo);
    await signIn(tester);
    await tester.tap(find.byKey(const Key('open-settings')));
    await tester.pumpAndSettle();
    await enterPin(tester, '4821');
    await tester.tap(find.byKey(const Key('change-pin')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('ask-field')), '4821');
    await tester.tap(find.byKey(const Key('ask-ok')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('ask-field')), '9999');
    await tester.tap(find.byKey(const Key('ask-ok')));
    await tester.pumpAndSettle();
    expect(repo.pin, '9999');

    await tester.tap(find.byKey(const Key('sign-out')));
    await tester.pumpAndSettle();
    expect(repo.signedIn, isFalse);
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
  });

  testWidgets('forgot password: request a code, then set a new password', (tester) async {
    final repo = FakeAccountsRepository();
    await pump(tester, repo);
    await tester.tap(find.byKey(const Key('forgot-password')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('forgot-email')), 'parent@example.test');
    await tester.tap(find.byKey(const Key('forgot-submit')));
    await tester.pumpAndSettle();
    expect(repo.resetCodes, hasLength(1));

    await tester.enterText(find.byKey(const Key('reset-code')), 'bad');
    await tester.enterText(find.byKey(const Key('reset-password')), 'A-brand-new-passphrase1');
    await tester.tap(find.byKey(const Key('reset-submit')));
    await tester.pumpAndSettle();
    expect(find.textContaining("That code didn't work"), findsOneWidget);

    await tester.enterText(find.byKey(const Key('reset-code')), 'good-reset');
    await tester.tap(find.byKey(const Key('reset-submit')));
    await tester.pumpAndSettle();
    expect(find.text('Password changed. You can sign in now.'), findsOneWidget);
  });

  testWidgets('a rejected password shows the localised password rules, in Macedonian too', (tester) async {
    await pump(tester, FakeAccountsRepository(), locale: const Locale('mk'));
    await tester.tap(find.byType(TextButton).first);
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('reg-email')), 'parent@example.test');
    await tester.enterText(find.byKey(const Key('reg-password')), 'short');
    await tester.tap(find.byKey(const Key('reg-terms')));
    await tester.tap(find.byKey(const Key('reg-submit')));
    await tester.pumpAndSettle();
    expect(find.text('Најмалку 10 знаци со големи и мали букви и број.'), findsWidgets);
  });

  testWidgets('confirm email: wrong code shows an error, right code returns to sign-in', (tester) async {
    await pump(tester, FakeAccountsRepository());
    await tester.tap(find.text('Create account'));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('reg-email')), 'parent@example.test');
    await tester.enterText(find.byKey(const Key('reg-password')), 'Correct-Horse-9');
    await tester.tap(find.byKey(const Key('reg-terms')));
    await tester.tap(find.byKey(const Key('reg-submit')));
    await tester.pumpAndSettle();
    await tester.enterText(find.byKey(const Key('confirm-userid')), 'u1');
    await tester.enterText(find.byKey(const Key('confirm-code')), 'bad');
    await tester.tap(find.byKey(const Key('confirm-submit')));
    await tester.pumpAndSettle();
    expect(find.text("That code didn't work."), findsOneWidget);
    await tester.enterText(find.byKey(const Key('confirm-code')), 'good');
    await tester.tap(find.byKey(const Key('confirm-submit')));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('login-submit')), findsOneWidget);
  });

  test('profile drafts serialise only the allowed fields (F01-R4)', () {
    const draft = ProfileDraft(displayName: 'Sunny', avatar: 'fox', ageBand: '5-7', appLanguage: 'mk', learningLanguage: 'en');
    expect(draft.toJson().keys.toSet(), {'displayName', 'avatar', 'ageBand', 'appLanguage', 'learningLanguage'});
  });
}
