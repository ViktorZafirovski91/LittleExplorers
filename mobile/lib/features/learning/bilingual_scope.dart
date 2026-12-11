import 'package:material_ui/material_ui.dart';

/// Carries the parent's bilingual on/off setting (F03-R4) down to the question screen without threading it through every
/// route. Without a scope (for example in isolated widget tests) the view is on.
class BilingualScope extends InheritedWidget {
  const BilingualScope({super.key, required this.enabled, required super.child});
  final bool enabled;

  static bool enabledOf(BuildContext context) => context.dependOnInheritedWidgetOfExactType<BilingualScope>()?.enabled ?? true;

  @override
  bool updateShouldNotify(BilingualScope old) => old.enabled != enabled;
}
