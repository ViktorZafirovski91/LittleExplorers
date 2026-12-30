import 'dart:ui' show Tristate;

import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/theme/characters.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:material_ui/material_ui.dart';

Widget host(Widget child, {double width = 320, double scale = 1}) => MaterialApp(
      home: MediaQuery(
        data: MediaQueryData(size: Size(width, 568), textScaler: TextScaler.linear(scale)),
        child: Scaffold(body: SizedBox(width: width, height: 568, child: child)),
      ),
    );

void main() {
  test('every avatar key the profile form offers can be drawn, and unknown keys fall back', () {
    expect(drawnAvatars, avatars, reason: 'keys must equal the server allowlist so existing profiles keep their character');
    for (final a in avatars) {
      expect(drawableAvatar(a), a);
    }
    expect(drawableAvatar('dragon-from-newer-server'), fallbackAvatar);
    expect(drawableAvatar(null), fallbackAvatar);
    expect(drawableAvatar(''), fallbackAvatar);
  });

  testWidgets('each character, the fallback and the mascot paint without error', (tester) async {
    await tester.pumpWidget(host(Wrap(children: [
      for (final a in [...drawnAvatars, 'unknown-key', fallbackAvatar]) AvatarView(avatar: a, size: 48),
      const MascotPair(),
    ])));
    expect(tester.takeException(), isNull);
    expect(find.byType(AvatarView), findsNWidgets(drawnAvatars.length + 2 + 2)); // plus the two in the mascot
    expect(find.byKey(const Key('mascot')), findsOneWidget);
  });

  testWidgets('avatar art is hidden from screen readers (decorative)', (tester) async {
    final handle = tester.ensureSemantics();
    await tester.pumpWidget(host(const AvatarView(avatar: 'fox')));
    expect(find.bySemanticsLabel(RegExp('.+')), findsNothing);
    handle.dispose();
  });

  testWidgets('picker tile: spoken name, selected state, tap, and 64 dp or larger', (tester) async {
    final handle = tester.ensureSemantics();
    var taps = 0;
    await tester.pumpWidget(host(Column(children: [
      AvatarChoice(key: const Key('avatar-fox'), avatar: 'fox', name: 'Fox', selected: true, onTap: () => taps++),
      AvatarChoice(key: const Key('avatar-owl'), avatar: 'owl', name: 'Owl', selected: false, onTap: () => taps++),
    ])));
    final fox = tester.getSemantics(find.byKey(const Key('avatar-fox')));
    expect(fox.label, 'Fox');
    expect(fox.flagsCollection.isSelected, Tristate.isTrue);
    expect(tester.getSemantics(find.byKey(const Key('avatar-owl'))).flagsCollection.isSelected, Tristate.isFalse);
    expect(find.byIcon(Icons.check), findsOneWidget, reason: 'selection is shown by a check, not colour alone');
    expect(tester.getSize(find.byKey(const Key('avatar-owl'))).shortestSide, greaterThanOrEqualTo(64));
    await tester.tap(find.byKey(const Key('avatar-owl')));
    expect(taps, 1);
    handle.dispose();
  });

  testWidgets('empty state at 320 px and 200 percent text does not overflow and keeps its message', (tester) async {
    await tester.pumpWidget(host(const MascotEmptyState(message: 'Сè уште нема омилени. Допри го срцето на некое прашање за да го чуваш овде.', messageKey: Key('msg')), scale: 2));
    expect(tester.takeException(), isNull);
    expect(find.byKey(const Key('msg')), findsOneWidget);
    expect(find.byKey(const Key('mascot')), findsOneWidget);
  });
}
