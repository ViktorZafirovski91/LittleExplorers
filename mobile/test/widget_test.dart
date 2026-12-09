import 'package:flutter/material.dart';
import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/main.dart';

void main() {
  testWidgets('shows English tagline', (tester) async {
    await tester.pumpWidget(const WhyApp(locale: Locale('en')));
    await tester.pumpAndSettle();
    expect(find.text('Ask why. Find out because.'), findsOneWidget);
  });

  testWidgets('shows Macedonian (Cyrillic) title', (tester) async {
    await tester.pumpWidget(const WhyApp(locale: Locale('mk')));
    await tester.pumpAndSettle();
    expect(find.text('ЗОШТО?'), findsOneWidget);
  });
}
