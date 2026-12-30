import 'package:material_ui/material_ui.dart';

import 'design_tokens.dart';

/// The two rooms of the app: [kid] (playful, large) and [parent] (calm, neutral).
abstract final class AppTheme {
  /// Bundled Nunito (regular and bold, SIL OFL, `assets/fonts/`), chosen by Viktor on 2026-12-23 (DP-C2 option B) after the
  /// glyph check of the Macedonian letters (`test/core/font_glyphs_test.dart`). Noto Sans is only the fallback for a glyph
  /// Nunito lacks: it is used when the device has it and is not bundled. Avoid italics in kid text (Macedonian italic forms).
  static const fontFamily = 'Nunito';
  static const fontFallback = <String>['Noto Sans'];

  static ThemeData kid() => _build(
        scheme: ColorScheme.fromSeed(seedColor: Tokens.sky).copyWith(
          primary: Tokens.sky,
          onPrimary: Colors.white,
          surface: Tokens.cream,
          onSurface: Tokens.ink,
          secondary: Tokens.leaf,
          onSecondary: Colors.white,
          tertiary: Tokens.berry,
          onTertiary: Colors.white,
        ),
        radius: Tokens.radiusKid,
        buttonHeight: Tokens.tapKid,
        bodySize: Tokens.kidBodySize,
      );

  static ThemeData parent() => _build(
        scheme: ColorScheme.fromSeed(seedColor: Tokens.parentPrimary).copyWith(
          primary: Tokens.parentPrimary,
          onPrimary: Colors.white,
          surface: Tokens.parentSurface,
          onSurface: Tokens.parentInk,
        ),
        radius: Tokens.radiusParent,
        buttonHeight: Tokens.tapMin,
        bodySize: Tokens.parentBodySize,
      );

  static ThemeData _build({
    required ColorScheme scheme,
    required double radius,
    required double buttonHeight,
    required double bodySize,
  }) {
    final shape = RoundedRectangleBorder(borderRadius: BorderRadius.circular(radius));
    final minSize = Size(buttonHeight, buttonHeight);
    final base = ThemeData(useMaterial3: true, colorScheme: scheme, fontFamily: fontFamily, fontFamilyFallback: fontFallback);
    return base.copyWith(
      scaffoldBackgroundColor: scheme.surface,
      materialTapTargetSize: MaterialTapTargetSize.padded,
      visualDensity: VisualDensity.standard,
      textTheme: base.textTheme.copyWith(
        bodyLarge: base.textTheme.bodyLarge?.copyWith(fontSize: bodySize),
        bodyMedium: base.textTheme.bodyMedium?.copyWith(fontSize: bodySize),
        headlineSmall: base.textTheme.headlineSmall?.copyWith(fontWeight: FontWeight.w700),
        titleLarge: base.textTheme.titleLarge?.copyWith(fontWeight: FontWeight.w700),
      ),
      filledButtonTheme: FilledButtonThemeData(
        style: FilledButton.styleFrom(minimumSize: minSize, shape: shape, textStyle: TextStyle(fontSize: bodySize, fontWeight: FontWeight.w700)),
      ),
      elevatedButtonTheme: ElevatedButtonThemeData(
        style: ElevatedButton.styleFrom(minimumSize: minSize, shape: shape, textStyle: TextStyle(fontSize: bodySize, fontWeight: FontWeight.w700)),
      ),
      outlinedButtonTheme: OutlinedButtonThemeData(
        style: OutlinedButton.styleFrom(minimumSize: minSize, shape: shape, side: BorderSide(color: scheme.primary, width: 2), textStyle: TextStyle(fontSize: bodySize, fontWeight: FontWeight.w700)),
      ),
      textButtonTheme: TextButtonThemeData(
        style: TextButton.styleFrom(minimumSize: minSize, shape: shape, textStyle: TextStyle(fontSize: bodySize, fontWeight: FontWeight.w700)),
      ),
      iconButtonTheme: IconButtonThemeData(
        style: IconButton.styleFrom(minimumSize: const Size(Tokens.tapMin, Tokens.tapMin)),
      ),
      cardTheme: CardThemeData(shape: shape, elevation: 0, color: scheme.surfaceContainerHighest),
      listTileTheme: ListTileThemeData(minVerticalPadding: Tokens.space3, shape: shape),
      chipTheme: ChipThemeData(shape: shape, padding: const EdgeInsets.all(Tokens.space3)),
      inputDecorationTheme: InputDecorationTheme(
        border: OutlineInputBorder(borderRadius: BorderRadius.circular(radius)),
        contentPadding: const EdgeInsets.symmetric(horizontal: Tokens.space4, vertical: Tokens.space4),
      ),
      focusColor: scheme.primary.withValues(alpha: 0.2),
    );
  }
}
