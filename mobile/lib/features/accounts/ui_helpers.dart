import 'package:flutter/services.dart';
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

/// Keeps passwords out of form state that outlives the action (QA D10): the portal's hidden semantics inputs
/// otherwise keep showing the typed password after sign-in. Call [clearSecrets] after success, before leaving, and
/// before disposing the controllers; a route pushed over this screen clears them too.
mixin ClearSecretsOnLeave<T extends StatefulWidget> on State<T> {
  /// The controllers holding passwords or other secrets of this form.
  List<TextEditingController> get secretControllers;

  void clearSecrets() {
    for (final c in secretControllers) {
      if (c.text.isNotEmpty) c.clear();
    }
  }

  bool _autofillFinished = false;

  /// Tells the platform the credentials form is done so password managers save ([save] true, after a successful
  /// submit) or discard them. Must run BEFORE [clearSecrets], otherwise the manager would save an empty password.
  /// Not verified on a real device or with a real password manager (see QA_REPORT_F01 section 8).
  void finishAutofill({required bool save}) {
    _autofillFinished = save;
    TextInput.finishAutofillContext(shouldSave: save);
  }

  /// Dispose-time counterpart: discards the context unless a successful submit already committed it.
  void discardAutofillIfOpen() {
    if (!_autofillFinished) TextInput.finishAutofillContext(shouldSave: false);
  }

  @override
  void didChangeDependencies() {
    super.didChangeDependencies();
    if (ModalRoute.of(context)?.isCurrent == false) clearSecrets();
  }
}
