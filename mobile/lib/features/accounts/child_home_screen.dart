import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../learning/learning_controller.dart';
import '../learning/learning_screens.dart';
import 'parent_gate.dart';
import 'session_controller.dart';
import 'ui_helpers.dart';

/// Child mode home: greeting and the categories (F04). Leaving it needs the parent gate.
class ChildHomeScreen extends StatelessWidget {
  const ChildHomeScreen({super.key, required this.controller, required this.learning});
  final SessionController controller;
  final LearningController learning;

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
      body: Column(children: [
        Padding(
          padding: const EdgeInsets.fromLTRB(16, 12, 16, 0),
          child: Row(children: [
            Text(avatarEmoji[profile.avatar] ?? '🙂', style: const TextStyle(fontSize: 40)),
            const SizedBox(width: 12),
            Expanded(child: Text(t.childHello(profile.displayName), style: Theme.of(context).textTheme.headlineSmall)),
          ]),
        ),
        Expanded(
          // Keyed by language and profile so switching either reloads in place.
          child: CategoriesView(
            key: ValueKey('${profile.id}/${controller.contentLanguage}'),
            learning: learning,
            language: controller.contentLanguage,
            ageBand: profile.ageBand,
          ),
        ),
      ]),
    );
  }
}
