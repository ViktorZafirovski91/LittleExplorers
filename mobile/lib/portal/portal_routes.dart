/// Deep-link routes of the web portal (ADR-0014). The app uses Flutter's default hash URL strategy, so the browser
/// address is `https://host/#/confirm-email?userId=...&token=...` and the route name seen by the Navigator is
/// `/confirm-email?userId=...&token=...`. The hash keeps the one-time token out of server logs and `Referer` headers.
class PortalRoutes {
  static const confirmEmail = '/confirm-email';
  static const resetPassword = '/reset-password';

  /// Parent dashboard (F05-R7): `/#/dashboard`. Signed out it shows sign-in and the dashboard follows once signed in; the route
  /// carries no ids or tokens.
  static const dashboard = '/dashboard';

  static bool isDashboard(String? name) => _uri(name)?.path == dashboard;

  /// Landing routes only; every other path falls back to the normal home (sign-in or profiles).
  static bool isLanding(String? name) {
    final path = _uri(name)?.path;
    return path == confirmEmail || path == resetPassword;
  }

  static Uri? _uri(String? name) => name == null ? null : Uri.tryParse(name);

  /// Query parameters of a route name; empty when it has none or cannot be parsed.
  static Map<String, String> query(String? name) => _uri(name)?.queryParameters ?? const {};

  static String path(String? name) => _uri(name)?.path ?? '/';
}
