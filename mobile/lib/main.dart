import 'package:material_ui/material_ui.dart';

import 'core/api_client.dart';
import 'core/bilingual_store.dart';
import 'core/locale_store.dart';
import 'core/storage_factory.dart';
import 'core/theme/app_theme.dart';
import 'core/theme/font_licence.dart';
import 'core/token_store.dart';
import 'features/accounts/accounts_repository.dart';
import 'features/accounts/auth_screens.dart';
import 'features/accounts/child_home_screen.dart';
import 'features/accounts/profile_screens.dart';
import 'features/accounts/session_controller.dart';
import 'features/dashboard/dashboard_controller.dart';
import 'features/learning/bilingual_scope.dart';
import 'features/language/language_ui.dart';
import 'features/learning/activity_controller.dart';
import 'features/learning/activity_repository.dart';
import 'features/learning/content_repository.dart';
import 'core/images/image_service.dart';
import 'features/learning/learning_controller.dart';
import 'features/learning/report_repository.dart';
import 'l10n/app_localizations.dart';

/// Backend address; override with --dart-define=API_BASE_URL=... (10.0.2.2 is the host from an Android emulator).
const apiBaseUrl = String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:5000');

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  registerFontLicences();
  final tokens = SecureTokenStore();
  final api = ApiClient(baseUrl: apiBaseUrl, tokens: tokens);
  final controller = SessionController(ApiAccountsRepository(api, tokens), modeStore: SecureModeStore(), localeStore: SecureLocaleStore(), bilingualStore: SecureBilingualStore());
  api.onUnauthorized = controller.handleUnauthorized;
  final storage = await openStorage();
  final content = ApiContentRepository(api, storage.releaseCache);
  // Premium text is only cached while someone is signed in.
  final learning = LearningController(content);
  final learningApi = ApiLearningRepository(api);
  final dashboard = DashboardController(learningApi);
  final activity = ActivityController(learningApi, reports: ApiReportRepository(api), store: storage.pendingEvents);
  controller.onDataErased = (ids) => activity.discardPending(profileIds: ids).catchError((Object _) {});
  final images = ImageService(api: api, store: storage.imageStore);
  controller.addListener(() {
    if (controller.mode != SessionMode.signedOut) return;
    learning.reset();
    activity.reset();
    dashboard.reset();
    images.clearCache().catchError((Object _) {}); // premium images must not stay on the device after sign-out
    content.clearEntitled().catchError((Object _) {}); // best effort; the full copy is also ignored while signed out
  });
  runApp(ImageServiceScope(
    service: images,
    child: WhyApp(controller: controller..start(), learning: learning, activity: activity, dashboard: dashboard),
  ));
}

class WhyApp extends StatelessWidget {
  const WhyApp({super.key, required this.controller, required this.learning, required this.activity, this.dashboard, this.locale});

  final SessionController controller;
  final LearningController learning;
  final ActivityController activity;

  /// Parent dashboard (F05); without it the profiles screen has no dashboard button.
  final DashboardController? dashboard;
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
        theme: controller.mode == SessionMode.child ? AppTheme.kid() : AppTheme.parent(),
        builder: (context, child) => BilingualScope(enabled: controller.bilingualEnabled, child: child!),
        home: switch (controller.mode) {
          SessionMode.loading => const Scaffold(body: Center(child: CircularProgressIndicator())),
          SessionMode.chooseLanguage => LanguagePickerScreen(controller: controller),
          SessionMode.signedOut => LoginScreen(controller: controller),
          SessionMode.parent => ProfilesScreen(controller: controller, dashboard: dashboard, learning: learning, reports: activity.reports),
          SessionMode.child => ChildHomeScreen(controller: controller, learning: learning, activity: activity),
        },
      ),
    );
  }
}
