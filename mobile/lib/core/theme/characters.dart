import 'dart:math' as math;

import 'package:material_ui/material_ui.dart';

import 'design_tokens.dart';

/// Placeholder character art for the explorer world (DP 06 stage 3), drawn in code so the app needs no image asset, no
/// new package and no network request. The commissioned cast (DP 05) replaces these painters later; the keys, sizes and
/// widgets below stay the same, so the swap touches only this file.

/// Avatar keys the app can draw, in picker order. They equal the server allowlist keys (existing profiles keep their key).
const drawnAvatars = ['fox', 'owl', 'bear', 'cat', 'dog', 'panda', 'lion', 'frog'];

/// Key used for a key this app version cannot draw (for example a character added by a newer server): never a crash.
const fallbackAvatar = 'explorer';

/// The key to draw for [avatar]: the same key if known, otherwise [fallbackAvatar].
String drawableAvatar(String? avatar) => drawnAvatars.contains(avatar) ? avatar! : fallbackAvatar;

/// A round character portrait (square [size]). Decorative: put the spoken name on the parent widget (Semantics) if the
/// avatar is the only content; beside a name it is hidden from screen readers.
class AvatarView extends StatelessWidget {
  const AvatarView({super.key, required this.avatar, this.size = 56});
  final String? avatar;
  final double size;

  @override
  Widget build(BuildContext context) {
    return ExcludeSemantics(
      child: SizedBox.square(
        dimension: size,
        child: CustomPaint(painter: _CharacterPainter(drawableAvatar(avatar))),
      ),
    );
  }
}

/// The mascot pair (DP 06 question 4, decided 2026-12-23: one animal plus a friend): a fox (Riki) with an owl friend (Mudri), named by Viktor 2026-12-24. The
/// names are not shown or spoken yet (Cyrillic spelling and personality are open). Decorative.
class MascotPair extends StatelessWidget {
  const MascotPair({super.key, this.height = 120});
  final double height;

  @override
  Widget build(BuildContext context) {
    final big = height;
    final small = height * 0.7;
    return ExcludeSemantics(
      child: SizedBox(
        key: const Key('mascot'),
        height: height,
        width: big + small * 0.7,
        child: Stack(children: [
          Positioned(left: 0, bottom: 0, child: AvatarView(avatar: 'fox', size: big)),
          Positioned(right: 0, bottom: 0, child: AvatarView(avatar: 'owl', size: small)),
        ]),
      ),
    );
  }
}

/// A friendly empty state for the kids' room: the mascot above the message. The message is the caller's existing,
/// reviewed text; nothing here is new copy.
class MascotEmptyState extends StatelessWidget {
  const MascotEmptyState({super.key, required this.message, this.messageKey});
  final String message;
  final Key? messageKey;

  @override
  Widget build(BuildContext context) {
    return Center(
      child: SingleChildScrollView(
        padding: const EdgeInsets.all(Tokens.space5),
        child: Column(mainAxisSize: MainAxisSize.min, children: [
          const MascotPair(),
          const SizedBox(height: Tokens.space4),
          Text(message, key: messageKey, textAlign: TextAlign.center, style: Theme.of(context).textTheme.titleMedium),
        ]),
      ),
    );
  }
}

/// One tile of the avatar picker: at least 72 dp, spoken name, and a selected state shown by a thick ring plus a check
/// badge (never colour alone). Tapping selects; the caller saves later.
class AvatarChoice extends StatelessWidget {
  const AvatarChoice({super.key, required this.avatar, required this.name, required this.selected, required this.onTap});
  final String avatar;
  final String name;
  final bool selected;
  final VoidCallback onTap;

  @override
  Widget build(BuildContext context) {
    const size = 72.0;
    return Semantics(
      button: true,
      selected: selected,
      label: name,
      excludeSemantics: true,
      onTap: onTap,
      child: InkWell(
        onTap: onTap,
        customBorder: const CircleBorder(),
        child: SizedBox.square(
          dimension: size + Tokens.space2,
          child: Stack(alignment: Alignment.center, children: [
            Container(
              width: size + Tokens.space2,
              height: size + Tokens.space2,
              decoration: BoxDecoration(
                shape: BoxShape.circle,
                border: Border.all(color: selected ? Tokens.ink : Colors.transparent, width: 4),
              ),
              alignment: Alignment.center,
              child: AvatarView(avatar: avatar, size: size - Tokens.space2),
            ),
            if (selected)
              PositionedDirectional(
                end: 0,
                bottom: 0,
                child: Container(
                  decoration: const BoxDecoration(color: Tokens.ink, shape: BoxShape.circle),
                  padding: const EdgeInsets.all(2),
                  child: const Icon(Icons.check, size: 18, color: Colors.white),
                ),
              ),
          ]),
        ),
      ),
    );
  }
}

class _Look {
  const _Look(this.background, this.head, this.detail, {this.face = const Color(0xFFFFF3E0)});
  final Color background;
  final Color head;
  final Color detail; // ears, patches, mane
  final Color face; // muzzle or face disc
}

const _looks = {
  'fox': _Look(Color(0xFFFFE6B0), Color(0xFFF07C2A), Color(0xFF5B2E1A)),
  'owl': _Look(Color(0xFFD9E6FF), Color(0xFF8B6B4A), Color(0xFF5A432D), face: Color(0xFFF3E3C3)),
  'bear': _Look(Color(0xFFEBDCCB), Color(0xFF8A5A3C), Color(0xFF5E3B26), face: Color(0xFFD9B38C)),
  'cat': _Look(Color(0xFFFFD9E6), Color(0xFF9AA3B5), Color(0xFF6C748A)),
  'dog': _Look(Color(0xFFDDEFD5), Color(0xFFC9935A), Color(0xFF7A4E2D)),
  'panda': _Look(Color(0xFFD9F0EE), Color(0xFFFFFFFF), Color(0xFF2B2B33)),
  'lion': _Look(Color(0xFFFFF0B8), Color(0xFFF2B84B), Color(0xFFC77A1E)),
  'frog': _Look(Color(0xFFD5F2D0), Color(0xFF4FB05A), Color(0xFF2F7F3A), face: Color(0xFFC8EBA8)),
  fallbackAvatar: _Look(Color(0xFFE6E1F5), Color(0xFFF2C9A0), Color(0xFFC9A25B)),
};

/// Draws one character on a 100 x 100 canvas scaled to fit. Round shapes only, no text, nothing scary.
class _CharacterPainter extends CustomPainter {
  _CharacterPainter(this.key);
  final String key;

  @override
  void paint(Canvas canvas, Size size) {
    final look = _looks[key]!;
    canvas.save();
    canvas.scale(size.width / 100, size.height / 100);
    final fill = Paint()..isAntiAlias = true;
    void circle(double x, double y, double r, Color c) => canvas.drawCircle(Offset(x, y), r, fill..color = c);
    void oval(double x, double y, double w, double h, Color c) =>
        canvas.drawOval(Rect.fromCenter(center: Offset(x, y), width: w, height: h), fill..color = c);
    void triangle(Offset a, Offset b, Offset c, Color color) =>
        canvas.drawPath(Path()..moveTo(a.dx, a.dy)..lineTo(b.dx, b.dy)..lineTo(c.dx, c.dy)..close(), fill..color = color);

    circle(50, 50, 50, look.background);
    final ink = Tokens.ink;

    // Behind the head: ears and mane.
    switch (key) {
      case 'fox' || 'cat':
        triangle(const Offset(24, 46), const Offset(26, 14), const Offset(48, 30), look.head);
        triangle(const Offset(76, 46), const Offset(74, 14), const Offset(52, 30), look.head);
        triangle(const Offset(29, 38), const Offset(29, 22), const Offset(41, 31), look.detail.withValues(alpha: 0.55));
        triangle(const Offset(71, 38), const Offset(71, 22), const Offset(59, 31), look.detail.withValues(alpha: 0.55));
      case 'bear' || 'panda':
        circle(27, 28, 11, look.detail);
        circle(73, 28, 11, look.detail);
      case 'dog':
        oval(21, 54, 20, 38, look.detail);
        oval(79, 54, 20, 38, look.detail);
      case 'lion':
        circle(50, 54, 40, look.detail);
        for (var i = 0; i < 12; i++) {
          final a = i * math.pi / 6;
          circle(50 + 38 * math.cos(a), 54 + 38 * math.sin(a), 8, look.detail);
        }
      case 'owl':
        triangle(const Offset(26, 40), const Offset(28, 12), const Offset(46, 28), look.head);
        triangle(const Offset(74, 40), const Offset(72, 12), const Offset(54, 28), look.head);
      case 'frog':
        circle(33, 28, 13, look.head);
        circle(67, 28, 13, look.head);
      case fallbackAvatar:
        break;
    }

    // Head.
    oval(50, 56, 62, 56, look.head);

    // Face details by character.
    switch (key) {
      case 'fox':
        oval(50, 68, 36, 24, look.face);
        triangle(const Offset(44, 62), const Offset(56, 62), const Offset(50, 69), look.detail);
      case 'owl':
        circle(36, 52, 14, look.face);
        circle(64, 52, 14, look.face);
        triangle(const Offset(45, 62), const Offset(55, 62), const Offset(50, 72), const Color(0xFFFFB020));
      case 'bear':
        oval(50, 68, 30, 22, look.face);
        oval(50, 63, 10, 7, look.detail);
      case 'cat':
        triangle(const Offset(46, 64), const Offset(54, 64), const Offset(50, 69), const Color(0xFFE0708F));
        final whisker = Paint()..color = look.detail..strokeWidth = 1.6..strokeCap = StrokeCap.round;
        for (final dy in [-3.0, 3.0]) {
          canvas.drawLine(Offset(34, 68 + dy), Offset(16, 66 + dy * 2), whisker);
          canvas.drawLine(Offset(66, 68 + dy), Offset(84, 66 + dy * 2), whisker);
        }
      case 'dog':
        oval(50, 68, 30, 22, look.face);
        oval(50, 63, 11, 8, look.detail);
      case 'panda':
        oval(36, 52, 15, 20, look.detail);
        oval(64, 52, 15, 20, look.detail);
        oval(50, 64, 9, 6, look.detail);
      case 'lion':
        oval(50, 66, 30, 22, look.face);
        oval(50, 62, 10, 7, look.detail);
      case 'frog':
        oval(50, 68, 40, 20, look.face);
      case fallbackAvatar:
        // A small explorer hat.
        canvas.drawArc(Rect.fromCenter(center: const Offset(50, 40), width: 62, height: 44), math.pi, math.pi, true, fill..color = look.detail);
        canvas.drawRRect(RRect.fromRectAndRadius(const Rect.fromLTWH(24, 38, 52, 6), const Radius.circular(3)), fill..color = const Color(0xFFA9833F));
    }

    // Eyes and smile (owl and frog get larger eyes).
    final bigEyes = key == 'owl' || key == 'frog';
    final eyeY = key == 'frog' ? 30.0 : (key == 'owl' ? 52.0 : 54.0);
    final eyeX = key == 'frog' ? 33.0 : (key == 'owl' ? 36.0 : 37.0);
    final r = bigEyes ? 7.0 : 4.5;
    for (final x in [eyeX, 100 - eyeX]) {
      if (key == 'frog') circle(x, eyeY, 10, Colors.white);
      circle(x, eyeY, r, key == 'panda' ? Colors.white : ink);
      if (key == 'panda') circle(x, eyeY, 3.2, ink);
      circle(x + 1.6, eyeY - 1.8, r * 0.3, Colors.white);
    }
    final smile = Paint()
      ..color = ink
      ..style = PaintingStyle.stroke
      ..strokeWidth = 2.4
      ..strokeCap = StrokeCap.round;
    canvas.drawArc(Rect.fromCenter(center: Offset(50, key == 'owl' ? 76 : 72), width: 18, height: 12), 0.15 * math.pi, 0.7 * math.pi, false, smile);
    canvas.restore();
  }

  @override
  bool shouldRepaint(_CharacterPainter old) => old.key != key;
}
