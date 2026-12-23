import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../learning/activity_controller.dart';
import '../learning/learning_controller.dart';
import '../learning/learning_screens.dart';
import 'parent_gate.dart';
import 'session_controller.dart';
import 'ui_helpers.dart';

/// Child mode home: greeting and the categories (F04). Leaving it needs the parent gate.
class ChildHomeScreen extends StatefulWidget {
  const ChildHomeScreen({super.key, required this.controller, required this.learning, required this.activity});
  final SessionController controller;
  final LearningController learning;
  final ActivityController activity;

  @override
  State<ChildHomeScreen> createState() => _ChildHomeScreenState();
}

class _ChildHomeScreenState extends State<ChildHomeScreen> with WidgetsBindingObserver {
  SessionController get controller => widget.controller;
  LearningController get learning => widget.learning;

  @override
  void initState() {
    super.initState();
    WidgetsBinding.instance.addObserver(this);
    widget.activity.bind(controller.active?.id);
    widget.activity.flush(); // events left over from an earlier run
    WidgetsBinding.instance.addPostFrameCallback((_) => widget.activity.loadFavorites());
  }

  @override
  void dispose() {
    WidgetsBinding.instance.removeObserver(this);
    super.dispose();
  }

  @override
  void didChangeAppLifecycleState(AppLifecycleState state) {
    if (state == AppLifecycleState.resumed) widget.activity.flush(); // retry what could not be sent
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final profile = controller.active!;
    return Scaffold(
      appBar: AppBar(title: Text(t.appTitle), actions: [
        // Icon only with a tooltip and spoken label: a small grown-ups control that also fits narrow phones at large text.
        IconButton(
          key: const Key('exit-child-mode'),
          icon: const Icon(Icons.lock),
          tooltip: t.exitChildMode,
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
            activity: widget.activity,
            language: controller.contentLanguage,
            ageBand: profile.ageBand,
          ),
        ),
      ]),
    );
  }
}
