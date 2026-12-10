import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import 'parent_gate.dart';
import 'session_controller.dart';
import 'ui_helpers.dart';

/// Child mode home. Placeholder until F04 (discovery); leaving it needs the parent gate.
class ChildHomeScreen extends StatelessWidget {
  const ChildHomeScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final profile = controller.active!;
    return Scaffold(
      appBar: AppBar(title: Text(t.appTitle), actions: [
        TextButton.icon(
          key: const Key('exit-child-mode'),
          icon: const Icon(Icons.lock),
          label: Text(t.exitChildMode),
          onPressed: () async {
            if (await showParentGate(context, controller, allowCreate: false)) controller.exitChildMode();
          },
        ),
      ]),
      body: Center(
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          Text(avatarEmoji[profile.avatar] ?? '🙂', style: const TextStyle(fontSize: 72)),
          Text(t.childHello(profile.displayName), style: Theme.of(context).textTheme.headlineMedium),
          Text(t.childHomePlaceholder),
        ]),
      ),
    );
  }
}
