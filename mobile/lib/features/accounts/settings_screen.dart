import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../language/language_ui.dart';
import 'export_screen.dart';
import 'models.dart';
import 'session_controller.dart';
import '../../core/ui/notes.dart';

/// Parent settings. Reached only through the parent gate.
class SettingsScreen extends StatefulWidget {
  const SettingsScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<SettingsScreen> createState() => _SettingsScreenState();
}

class _SettingsScreenState extends State<SettingsScreen> {
  SessionController get controller => widget.controller;

  /// Null until known, and when the call fails: the cancel action is then simply not offered.
  AccountStatus? _status;

  @override
  void initState() {
    super.initState();
    _loadStatus();
  }

  Future<void> _loadStatus() async {
    AccountStatus? status;
    try {
      status = await controller.accountStatus();
    } on ApiException {
      status = null;
    }
    if (mounted) setState(() => _status = status);
  }

  Future<String?> _ask(BuildContext context, String title, {required bool obscure, int? maxLength, TextInputType? type}) {
    final t = AppLocalizations.of(context)!;
    final field = TextEditingController();
    return showDialog<String>(
      context: context,
      builder: (c) => AlertDialog(
        title: Text(title),
        content: TextField(key: const Key('ask-field'), controller: field, autofocus: true, obscureText: obscure, maxLength: maxLength, keyboardType: type),
        actions: [
          TextButton(onPressed: () => Navigator.of(c).pop(), child: Text(t.cancel)),
          FilledButton(key: const Key('ask-ok'), onPressed: () => Navigator.of(c).pop(field.text), child: Text(t.confirm)),
        ],
      ),
    );
  }

  Future<void> _changePin(BuildContext context) async {
    final t = AppLocalizations.of(context)!;
    final current = await _ask(context, t.currentPin, obscure: true, maxLength: 4, type: TextInputType.number);
    if (current == null || !context.mounted) return;
    final next = await _ask(context, t.createPin, obscure: true, maxLength: 4, type: TextInputType.number);
    if (next == null || !context.mounted) return;
    if (!isValidPin(next)) {
      showNote(ScaffoldMessenger.of(context), t.pinInvalid);
      return;
    }
    try {
      await controller.setPin(next, currentPin: current);
      if (context.mounted) showNote(ScaffoldMessenger.of(context), t.pinChanged);
    } on ApiException catch (e) {
      if (context.mounted) {
        showNote(ScaffoldMessenger.of(context), e.failure == ApiFailure.forbidden ? t.pinWrong : errorText(t, e));
      }
    }
  }

  Future<void> _deleteAccount(BuildContext context) async {
    final t = AppLocalizations.of(context)!;
    final navigator = Navigator.of(context);
    final messenger = ScaffoldMessenger.of(context);
    final password = await showDialog<String>(
      context: context,
      builder: (c) {
        final field = TextEditingController();
        return AlertDialog(
          title: Text(t.deleteAccount),
          content: Column(mainAxisSize: MainAxisSize.min, children: [
            Text(t.deleteAccountWarning),
            TextField(key: const Key('delete-password'), controller: field, obscureText: true, decoration: InputDecoration(labelText: t.deleteAccountConfirm)),
          ]),
          actions: [
            TextButton(onPressed: () => Navigator.of(c).pop(), child: Text(t.cancel)),
            FilledButton(key: const Key('delete-account-confirm'), onPressed: () => Navigator.of(c).pop(field.text), child: Text(t.delete)),
          ],
        );
      },
    );
    if (password == null || password.isEmpty || !context.mounted) return;
    try {
      await controller.deleteAccount(password);
      navigator.popUntil((r) => r.isFirst);
      // The root messenger outlives this screen, so the note is still shown on the sign-in screen.
      showNote(messenger, t.accountDeletionRequested, duration: const Duration(seconds: 10));
    } on ApiException catch (e) {
      if (context.mounted) {
        showNote(ScaffoldMessenger.of(context), e.failure == ApiFailure.forbidden ? t.incorrectPassword : errorText(t, e));
      }
    }
  }

  Future<void> _cancelDeletion(BuildContext context) async {
    final t = AppLocalizations.of(context)!;
    final messenger = ScaffoldMessenger.of(context);
    try {
      await controller.cancelAccountDeletion();
      showNote(messenger, t.cancelDeletionDone);
      await _loadStatus();
    } on ApiException catch (e) {
      showNote(messenger, errorText(t, e));
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.settings)),
      body: ListView(children: [
        ListenableBuilder(
          listenable: controller,
          builder: (context, _) => ListTile(
            key: const Key('change-language'),
            leading: const Icon(Icons.language),
            title: Text(t.appLanguage),
            subtitle: Text(languageName(t, controller.uiLanguage)),
            onTap: () => showLanguageDialog(context, controller),
          ),
        ),
        ListenableBuilder(
          listenable: controller,
          builder: (context, _) => SwitchListTile(
            key: const Key('bilingual-setting'),
            secondary: const Icon(Icons.translate),
            title: Text(t.bilingualSetting),
            subtitle: Text(t.bilingualSettingHelp),
            value: controller.bilingualEnabled,
            onChanged: controller.setBilingualEnabled,
          ),
        ),
        ListTile(key: const Key('change-pin'), leading: const Icon(Icons.pin), title: Text(t.changePin), onTap: () => _changePin(context)),
        ListTile(
          key: const Key('export-data'),
          leading: const Icon(Icons.download),
          title: Text(t.exportData),
          onTap: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => ExportScreen(controller: controller))),
        ),
        ListTile(
          key: const Key('sign-out'),
          leading: const Icon(Icons.logout),
          title: Text(t.signOut),
          onTap: () async {
            final navigator = Navigator.of(context);
            await controller.signOut();
            navigator.popUntil((r) => r.isFirst);
          },
        ),
        ListTile(key: const Key('delete-account'), leading: const Icon(Icons.delete_forever), title: Text(t.deleteAccount), onTap: () => _deleteAccount(context)),
        if (_status case AccountStatus(deletionPending: true, :final deletionScheduledFor))
          ListTile(
            key: const Key('cancel-deletion'),
            leading: const Icon(Icons.restore_from_trash),
            title: Text(t.cancelDeletion),
            subtitle: Text(deletionScheduledFor == null ? t.cancelDeletionHelp : t.cancelDeletionScheduled(deletionScheduledFor)),
            onTap: () => _cancelDeletion(context),
          ),
      ]),
    );
  }
}
