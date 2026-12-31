import 'package:material_ui/material_ui.dart';

import '../../features/accounts/models.dart';
import '../../l10n/app_localizations.dart';

String errorText(AppLocalizations t, Object error) {
  if (error is ApiException) {
    return switch (error.failure) {
      ApiFailure.limitReached => t.limitReached,
      ApiFailure.network => t.networkError,
      ApiFailure.rateLimited => t.rateLimited,
      _ => t.genericError,
    };
  }
  return t.genericError;
}

String languageName(AppLocalizations t, String code) => code == 'mk' ? t.languageMk : t.languageEn;

/// Shows a short note, replacing any note still on screen. Without the dismiss, Material queues snackbars, so a
/// long one ("Deletion requested", 10 s) would hold back the next note until it expires.
void showNote(ScaffoldMessengerState messenger, String text, {Duration? duration}) {
  messenger
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(text), duration: duration ?? const Duration(seconds: 4)));
}

void showError(BuildContext context, Object error) =>
    showNote(ScaffoldMessenger.of(context), errorText(AppLocalizations.of(context)!, error));

/// Error text announced by screen readers when it appears (also the browser's accessibility tree on web).
class LiveError extends StatelessWidget {
  const LiveError(this.text, {super.key});
  final String text;

  @override
  Widget build(BuildContext context) =>
      Semantics(liveRegion: true, child: Text(text, style: TextStyle(color: Theme.of(context).colorScheme.error)));
}
