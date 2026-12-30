import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/theme/app_theme.dart';
import 'package:little_explorers/core/theme/design_tokens.dart';
import 'package:material_ui/material_ui.dart';

void main() {
  group('contrast (WCAG AA, 4.5:1 for text)', () {
    test('kid room text pairs', () {
      expect(contrastRatio(Tokens.ink, Tokens.cream), greaterThanOrEqualTo(4.5));
      expect(contrastRatio(Colors.white, Tokens.sky), greaterThanOrEqualTo(4.5));
      for (final accent in [Tokens.leaf, Tokens.berry, Tokens.grape]) {
        expect(contrastRatio(Colors.white, accent), greaterThanOrEqualTo(4.5));
      }
      expect(contrastRatio(Tokens.ink, Tokens.sun), greaterThanOrEqualTo(4.5));
    });
    test('kid and parent scheme on-colour pairs', () {
      for (final s in [AppTheme.kid().colorScheme, AppTheme.parent().colorScheme]) {
        for (final pair in [(s.onPrimary, s.primary), (s.onSecondary, s.secondary), (s.onTertiary, s.tertiary), (s.onSurface, s.surface), (s.onError, s.error)]) {
          expect(contrastRatio(pair.$1, pair.$2), greaterThanOrEqualTo(4.5));
        }
      }
    });
    test('parent room text pairs', () {
      expect(contrastRatio(Tokens.parentInk, Tokens.parentSurface), greaterThanOrEqualTo(4.5));
      expect(contrastRatio(Colors.white, Tokens.parentPrimary), greaterThanOrEqualTo(4.5));
    });
    test('contrastRatio is 21 for black on white and 1 for equal colours', () {
      expect(contrastRatio(Colors.black, Colors.white), closeTo(21, 0.01));
      expect(contrastRatio(Colors.red, Colors.red), closeTo(1, 0.001));
    });
  });

  group('tap targets', () {
    test('kid buttons are at least 56 and parent buttons at least 48', () {
      final kid = AppTheme.kid();
      final parent = AppTheme.parent();
      for (final size in [
        kid.filledButtonTheme.style!.minimumSize!.resolve({}),
        kid.elevatedButtonTheme.style!.minimumSize!.resolve({}),
        kid.outlinedButtonTheme.style!.minimumSize!.resolve({}),
        kid.textButtonTheme.style!.minimumSize!.resolve({}),
      ]) {
        expect(size!.height, greaterThanOrEqualTo(Tokens.tapKid));
      }
      expect(parent.filledButtonTheme.style!.minimumSize!.resolve({})!.height, greaterThanOrEqualTo(Tokens.tapMin));
      expect(kid.iconButtonTheme.style!.minimumSize!.resolve({})!.width, greaterThanOrEqualTo(Tokens.tapMin));
    });
    test('both themes pad small targets to the minimum', () {
      expect(AppTheme.kid().materialTapTargetSize, MaterialTapTargetSize.padded);
      expect(AppTheme.parent().materialTapTargetSize, MaterialTapTargetSize.padded);
    });
  });

  test('kid body text is larger than parent body text', () {
    expect(AppTheme.kid().textTheme.bodyLarge!.fontSize!, greaterThan(AppTheme.parent().textTheme.bodyLarge!.fontSize!));
  });

  test('category accents wrap around', () {
    expect(Tokens.categoryAccent(0), Tokens.categoryAccent(Tokens.categoryAccents.length));
  });

  testWidgets('a long label at 200 percent text scale in a narrow width wraps without overflow', (tester) async {
    await tester.pumpWidget(MaterialApp(
      theme: AppTheme.kid(),
      builder: (c, child) => MediaQuery(data: MediaQuery.of(c).copyWith(textScaler: const TextScaler.linear(2)), child: child!),
      home: Scaffold(
        body: Center(
          child: SizedBox(width: 220, child: FilledButton(onPressed: () {}, child: const Text('Прикажи ми повеќе прашања', textAlign: TextAlign.center))),
        ),
      ),
    ));
    expect(tester.getSize(find.byType(FilledButton)).height, greaterThanOrEqualTo(Tokens.tapKid));
    expect(tester.takeException(), isNull);
  });
}
