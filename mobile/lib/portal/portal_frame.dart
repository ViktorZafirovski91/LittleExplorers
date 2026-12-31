import 'package:material_ui/material_ui.dart';

/// Width of the parent portal's content column on wide screens.
const double portalMaxWidth = 720;

/// Responsive frame for the web portal: below [portalMaxWidth] the screen fills the window (same as on the phone); on wider
/// windows the content is a centred column with a divider on each side, so forms and lists stay readable.
class PortalFrame extends StatelessWidget {
  const PortalFrame({super.key, required this.child});
  final Widget child;

  @override
  Widget build(BuildContext context) {
    final outline = Theme.of(context).colorScheme.outlineVariant;
    return ColoredBox(
      color: Theme.of(context).colorScheme.surfaceContainerLow,
      child: Center(
        child: ConstrainedBox(
          constraints: const BoxConstraints(maxWidth: portalMaxWidth),
          child: DecoratedBox(
            decoration: BoxDecoration(border: Border.symmetric(vertical: BorderSide(color: outline))),
            child: ClipRect(child: child),
          ),
        ),
      ),
    );
  }
}
