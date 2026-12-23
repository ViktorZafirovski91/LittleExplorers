import 'package:material_ui/material_ui.dart';

import 'design_tokens.dart';

/// Text colour that reads on a category accent: indigo on sun yellow, white on the rest (both at least 4.5:1).
Color onAccent(Color accent) => accent == Tokens.sun ? Tokens.ink : Colors.white;

/// A big rounded colour tile (kids' room): at least 120 px high, grows with text, one tap target.
class AccentTile extends StatelessWidget {
  const AccentTile({super.key, required this.color, required this.onTap, required this.child, this.minHeight = 120});
  final Color color;
  final VoidCallback onTap;
  final Widget child;
  final double minHeight;

  @override
  Widget build(BuildContext context) {
    final fg = onAccent(color);
    return Material(
      color: color,
      borderRadius: BorderRadius.circular(Tokens.radiusKid),
      clipBehavior: Clip.antiAlias,
      child: InkWell(
        onTap: onTap,
        child: ConstrainedBox(
          constraints: BoxConstraints(minHeight: minHeight),
          child: Padding(
            padding: const EdgeInsets.all(Tokens.space4),
            child: DefaultTextStyle.merge(style: TextStyle(color: fg), child: IconTheme.merge(data: IconThemeData(color: fg), child: child)),
          ),
        ),
      ),
    );
  }
}

/// Lays children out in equal-width columns (2 on phones, 3 from 600 px, 4 from 900 px, 1 when text is scaled to 150 percent
/// or more on a phone, so long names are not squeezed), no fixed pixel widths.
class TileGrid extends StatelessWidget {
  const TileGrid({super.key, required this.children});
  final List<Widget> children;

  @override
  Widget build(BuildContext context) {
    return LayoutBuilder(builder: (context, c) {
      final bigText = MediaQuery.textScalerOf(context).scale(10) >= 15;
      final columns = c.maxWidth >= 900 ? 4 : (c.maxWidth >= 600 ? 3 : (bigText ? 1 : 2));
      final width = (c.maxWidth - Tokens.space3 * (columns - 1)) / columns;
      return Wrap(
        spacing: Tokens.space3,
        runSpacing: Tokens.space3,
        children: [for (final w in children) SizedBox(width: width, child: w)],
      );
    });
  }
}

/// Stars for a quiz result: [earned] filled, the rest outlined. Decorative: the result text carries the meaning.
class StarRow extends StatelessWidget {
  const StarRow({super.key, required this.earned, required this.total});
  final int earned;
  final int total;

  @override
  Widget build(BuildContext context) {
    return ExcludeSemantics(
      child: Wrap(
        alignment: WrapAlignment.center,
        spacing: Tokens.space2,
        children: [
          for (var i = 0; i < total; i++)
            Icon(i < earned ? Icons.star_rounded : Icons.star_border_rounded, size: 48, color: i < earned ? Tokens.sun : Tokens.ink.withValues(alpha: 0.4)),
        ],
      ),
    );
  }
}
