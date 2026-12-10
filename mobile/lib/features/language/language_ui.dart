import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../accounts/models.dart';
import '../accounts/session_controller.dart';
import '../accounts/ui_helpers.dart';

/// First-launch screen (F03-R1): languages by native name, pre-selected from the device locale.
class LanguagePickerScreen extends StatefulWidget {
  const LanguagePickerScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<LanguagePickerScreen> createState() => _LanguagePickerScreenState();
}

class _LanguagePickerScreenState extends State<LanguagePickerScreen> {
  late String _selected = widget.controller.deviceLanguage;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      body: SafeArea(
        child: Padding(
          padding: const EdgeInsetsDirectional.all(24),
          child: Column(crossAxisAlignment: CrossAxisAlignment.stretch, children: [
            const Spacer(),
            Text(t.chooseLanguageTitle, style: Theme.of(context).textTheme.headlineMedium),
            const SizedBox(height: 16),
            RadioGroup<String>(
              groupValue: _selected,
              onChanged: (v) => setState(() => _selected = v ?? _selected),
              child: Column(children: [
                for (final code in supportedLanguages)
                  RadioListTile<String>(key: Key('lang-$code'), value: code, title: Text(languageName(t, code))),
              ]),
            ),
            const SizedBox(height: 16),
            FilledButton(
              key: const Key('language-continue'),
              onPressed: () => widget.controller.chooseLanguage(_selected),
              child: Text(t.continueLabel),
            ),
            const Spacer(),
          ]),
        ),
      ),
    );
  }
}

/// Lets the user change the app language later (settings, sign-in screen).
Future<void> showLanguageDialog(BuildContext context, SessionController controller) async {
  final t = AppLocalizations.of(context)!;
  final picked = await showDialog<String>(
    context: context,
    builder: (c) => SimpleDialog(
      title: Text(t.appLanguage),
      children: [
        for (final code in supportedLanguages)
          SimpleDialogOption(
            key: Key('pick-lang-$code'),
            onPressed: () => Navigator.of(c).pop(code),
            child: Text(languageName(t, code)),
          ),
      ],
    ),
  );
  if (picked != null) await controller.setAppLanguage(picked);
}

/// Shown on content that has no approved translation in the chosen language (F03-R6).
class NotInYourLanguageLabel extends StatelessWidget {
  const NotInYourLanguageLabel({super.key});

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Chip(avatar: const Icon(Icons.translate, size: 18), label: Text(t.notInYourLanguage));
  }
}
