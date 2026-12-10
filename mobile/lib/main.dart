import 'package:flutter/material.dart';
import 'package:flutter_localizations/flutter_localizations.dart';

import 'core/api_client.dart';
import 'core/locale_store.dart';
import 'core/token_store.dart';
import 'features/accounts/accounts_repository.dart';
import 'features/accounts/auth_screens.dart';
import 'features/accounts/child_home_screen.dart';
import 'features/accounts/profile_screens.dart';
import 'features/accounts/session_controller.dart';
import 'features/language/language_ui.dart';
import 'l10n/app_localizations.dart';

/// Backend address; override with --dart-define=API_BASE_URL=... (10.0.2.2 is the host from an Android emulator).
const apiBaseUrl = String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:5000');

void main() {
  final tokens = SecureTokenStore();
  final api = ApiClient(baseUrl: apiBaseUrl, tokens: tokens);
  final controller = SessionController(ApiAccountsRepository(api, tokens), modeStore: SecureModeStore(), localeStore: SecureLocaleStore());
  api.onUnauthorized = controller.handleUnauthorized;
  runApp(WhyApp(controller: controller..start()));
}

class WhyApp extends StatelessWidget {
  const WhyApp({super.key, required this.controller, this.locale});

  final SessionController controller;
  final Locale? locale;

  @override
  Widget build(BuildContext context) {
    return ListenableBuilder(
      listenable: controller,
      builder: (context, _) => MaterialApp(
        locale: locale ?? Locale(controller.uiLanguage),
        onGenerateTitle: (c) => AppLocalizations.of(c)!.appTitle,
        localizationsDelegates: [
          AppLocalizations.delegate,
          ...GlobalMaterialLocalizations.delegates,
        ],
        supportedLocales: AppLocalizations.supportedLocales,
        theme: ThemeData(colorSchemeSeed: Colors.teal, useMaterial3: true),
        home: switch (controller.mode) {
          SessionMode.loading => const Scaffold(body: Center(child: CircularProgressIndicator())),
          SessionMode.chooseLanguage => LanguagePickerScreen(controller: controller),
          SessionMode.signedOut => LoginScreen(controller: controller),
          SessionMode.parent => ProfilesScreen(controller: controller),
          SessionMode.child => ChildHomeScreen(controller: controller),
        },
      ),
    );
  }
}
