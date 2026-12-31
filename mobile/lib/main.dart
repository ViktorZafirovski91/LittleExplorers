import 'dart:math' show Random;

import 'package:flutter/foundation.dart' show kIsWeb;
import 'package:flutter/semantics.dart';
import 'package:material_ui/material_ui.dart';

import 'core/api_client.dart';
import 'core/bilingual_store.dart';
import 'core/locale_store.dart';
import 'core/storage_factory.dart';
import 'core/theme/app_theme.dart';
import 'core/theme/font_licence.dart';
import 'core/refresh_lock.dart';
import 'core/token_store.dart';
import 'core/web_storage.dart';
import 'core/web_token_store.dart';
import 'features/accounts/accounts_repository.dart';
import 'features/accounts/auth_screens.dart';
import 'features/accounts/child_home_screen.dart';
import 'features/accounts/profile_screens.dart';
import 'features/accounts/session_controller.dart';
import 'features/dashboard/dashboard_controller.dart';
import 'features/dashboard/dashboard_screen.dart';
import 'features/learning/bilingual_scope.dart';
import 'features/language/language_ui.dart';
import 'features/learning/activity_controller.dart';
import 'features/learning/activity_repository.dart';
import 'features/learning/content_repository.dart';
import 'core/images/image_service.dart';
import 'features/learning/learning_controller.dart';
import 'features/learning/report_repository.dart';
import 'l10n/app_localizations.dart';
import 'portal/landing_screens.dart';
import 'portal/portal_frame.dart';
import 'portal/portal_routes.dart';

/// Backend address; override with --dart-define=API_BASE_URL=... (10.0.2.2 is the host from an Android emulator).
const apiBaseUrl = String.fromEnvironment('API_BASE_URL', defaultValue: 'http://10.0.2.2:5000');

/// On web the app is the parent portal (ADR-0014): account screens only, no child mode. Build with
/// --dart-define=PORTAL=false to get the old local test preview (P1) with the learning screens on web.
const portalBuild = bool.fromEnvironment('PORTAL', defaultValue: true);
final bool isPortal = kIsWeb && portalBuild;

Future<void> main() async {
  WidgetsFlutterBinding.ensureInitialized();
  registerFontLicences();
  // The browser calls the same origin that served the page (the host proxies /api); flutter_secure_storage is not used on web.
  if (isPortal) SemanticsBinding.instance.ensureSemantics(); // canvas UI: the accessibility tree stays on for the life of the page (handle never released)
  final String baseUrl = isPortal && !const bool.hasEnvironment('API_BASE_URL') ? Uri.base.origin : apiBaseUrl;
  final TokenStore tokens;
  if (isPortal) {
    final session = openSessionStorage();
    // Before anything reads the token: a duplicated tab (inherited sessionStorage) starts signed out, locally only.
    await claimTabOrDiscardSession(TabOwnership(createTabLocks(), SessionTabIdStore(session), _newTabId), session);
    tokens = WebTokenStore(session);
  } else {
    tokens = SecureTokenStore();
  }
  // Refreshes run under the cross-tab navigator.locks lock on web (createRefreshLock), in-process on phones.
  final api = ApiClient(baseUrl: baseUrl, tokens: tokens, refreshLock: createRefreshLock());
  final controller = SessionController(ApiAccountsRepository(api, tokens),
      modeStore: isPortal ? MemoryModeStore() : SecureModeStore(),
      localeStore: isPortal ? WebLocaleStore(openLocalStorage()) : SecureLocaleStore(),
      bilingualStore: isPortal ? MemoryBilingualStore() : SecureBilingualStore(),
      skipLanguagePicker: isPortal);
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
    child: WhyApp(controller: controller..start(), learning: learning, activity: activity, dashboard: dashboard, portal: isPortal),
  ));
}

String _newTabId() => '${DateTime.now().microsecondsSinceEpoch.toRadixString(36)}-${Random().nextInt(0x7fffffff).toRadixString(36)}';

class WhyApp extends StatelessWidget {
  const WhyApp({super.key, required this.controller, required this.learning, required this.activity, this.dashboard, this.locale, this.portal = false});

  final SessionController controller;
  final LearningController learning;
  final ActivityController activity;

  /// Parent dashboard (F05); without it the profiles screen has no dashboard button. On the portal it is the landing screen.
  final DashboardController? dashboard;
  final Locale? locale;

  /// Web parent portal: centred responsive column, deep-link landing routes, no child mode.
  final bool portal;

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
        builder: (context, child) {
          final scoped = BilingualScope(enabled: controller.bilingualEnabled, child: child!);
          return portal ? PortalFrame(child: scoped) : scoped;
        },
        // Email links open /confirm-email?... and /reset-password?... (hash URL); anything else is the normal home.
        onGenerateInitialRoutes: (name) => [portal && PortalRoutes.isLanding(name) ? _landing(name) : _homeRoute(name)],
        onGenerateRoute: (settings) => portal && PortalRoutes.isLanding(settings.name) ? _landing(settings.name) : _homeRoute(settings.name),
      ),
    );
  }

  Widget _home(BuildContext context) => switch (controller.mode) {
        SessionMode.loading => const Scaffold(body: Center(child: CircularProgressIndicator())),
        SessionMode.chooseLanguage => LanguagePickerScreen(controller: controller),
        SessionMode.signedOut => LoginScreen(controller: controller),
        // Portal: the dashboard is the landing screen once there is a child to show; with none, the profiles screen invites to add one.
        SessionMode.parent when portal && dashboard != null && controller.profiles.isNotEmpty =>
          DashboardScreen(session: controller, dashboard: dashboard!, learning: learning, reports: activity.reports, portal: true),
        SessionMode.parent => ProfilesScreen(controller: controller, dashboard: dashboard, learning: learning, reports: activity.reports, portal: portal),
        SessionMode.child => ChildHomeScreen(controller: controller, learning: learning, activity: activity),
      };

  /// `/dashboard` on the portal is the home route under its own name (so the address bar keeps `#/dashboard`); signed out it
  /// shows sign-in, and the dashboard replaces it after sign-in.
  Route<void> _homeRoute([String? name]) => MaterialPageRoute<void>(
      settings: RouteSettings(name: portal && PortalRoutes.isDashboard(name) ? PortalRoutes.dashboard : '/'), builder: (_) => ListenableBuilder(listenable: controller, builder: (context, _) => _home(context)));

  Route<void> _landing(String? name) {
    final q = PortalRoutes.query(name);
    final screen = PortalRoutes.path(name) == PortalRoutes.confirmEmail
        ? ConfirmEmailLandingScreen(controller: controller, userId: q['userId'], token: q['token'])
        : ResetPasswordLandingScreen(controller: controller, email: q['email'], token: q['token']);
    return MaterialPageRoute<void>(settings: RouteSettings(name: name), builder: (_) => screen);
  }
}
