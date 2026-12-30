import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import 'models.dart';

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

/// Spoken and written name of a drawn avatar (screen readers read it on the picker tiles); unknown keys get the generic word.
String avatarName(AppLocalizations t, String key) => switch (key) {
      'fox' => t.avatarFox,
      'owl' => t.avatarOwl,
      'bear' => t.avatarBear,
      'cat' => t.avatarCat,
      'dog' => t.avatarDog,
      'panda' => t.avatarPanda,
      'lion' => t.avatarLion,
      'frog' => t.avatarFrog,
      _ => t.avatar,
    };

String languageName(AppLocalizations t, String code) => code == 'mk' ? t.languageMk : t.languageEn;

void showError(BuildContext context, Object error) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(errorText(AppLocalizations.of(context)!, error))));
}

/// Error text announced by screen readers when it appears (also the browser's accessibility tree on web).
class LiveError extends StatelessWidget {
  const LiveError(this.text, {super.key});
  final String text;

  @override
  Widget build(BuildContext context) =>
      Semantics(liveRegion: true, child: Text(text, style: TextStyle(color: Theme.of(context).colorScheme.error)));
}
