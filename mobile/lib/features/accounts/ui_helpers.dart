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

const avatarEmoji = {
  'fox': '🦊', 'owl': '🦉', 'bear': '🐻', 'cat': '🐱', 'dog': '🐶', 'panda': '🐼', 'lion': '🦁', 'frog': '🐸',
};

String languageName(AppLocalizations t, String code) => code == 'mk' ? t.languageMk : t.languageEn;

void showError(BuildContext context, Object error) {
  ScaffoldMessenger.of(context)
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(errorText(AppLocalizations.of(context)!, error))));
}
