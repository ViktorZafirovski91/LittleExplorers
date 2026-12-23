import 'package:material_ui/material_ui.dart';

/// Design tokens for the explorer-world look (decision paper 06, stage 1).
/// Values are placeholders until Viktor confirms palette and font (DP 06 questions 2 and 3).
abstract final class Tokens {
  // Kids' room palette: warm cream, deep indigo text, five category accents.
  static const cream = Color(0xFFFFF8E7);
  static const creamDeep = Color(0xFFFCEFCB);
  static const ink = Color(0xFF1F2A5A);
  static const sun = Color(0xFFFFC93C);
  static const sky = Color(0xFF1E6FD9);
  static const leaf = Color(0xFF2E9E5B);
  static const berry = Color(0xFFD6457A);
  static const grape = Color(0xFF7B4FD0);

  /// One accent per category, in order; use [categoryAccent] to pick by index.
  static const categoryAccents = [sky, leaf, berry, grape, sun];
  static Color categoryAccent(int index) => categoryAccents[index % categoryAccents.length];

  // Grown-ups' room palette: calm neutral blue-grey.
  static const parentPrimary = Color(0xFF35526E);
  static const parentSurface = Color(0xFFF4F6F8);
  static const parentInk = Color(0xFF1B2733);

  // Shape (kid room uses the large radii, parent room the small one).
  static const radiusKid = 24.0;
  static const radiusParent = 12.0;

  // Spacing scale.
  static const space1 = 4.0;
  static const space2 = 8.0;
  static const space3 = 12.0;
  static const space4 = 16.0;
  static const space5 = 24.0;
  static const space6 = 32.0;

  // Tap targets in logical px (Android guideline 48 dp; kids' primary actions 56 and up).
  static const tapMin = 48.0;
  static const tapKid = 56.0;
  static const tapKidLarge = 72.0;
  static const minGap = 12.0;

  // Body text size for the kid room (DP 06 section 2: 18-20 for ages 5-7).
  static const kidBodySize = 18.0;
  static const parentBodySize = 16.0;
}

/// WCAG 2.x contrast ratio between two opaque colours (1 to 21).
double contrastRatio(Color a, Color b) {
  final la = a.computeLuminance();
  final lb = b.computeLuminance();
  final hi = la > lb ? la : lb;
  final lo = la > lb ? lb : la;
  return (hi + 0.05) / (lo + 0.05);
}
