import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';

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
