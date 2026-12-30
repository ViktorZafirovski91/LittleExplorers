import 'dart:io';
import 'dart:typed_data';

import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/theme/app_theme.dart';

/// Reads the code points a TrueType font maps (cmap formats 4 and 12), so the glyph check of F03-R8 / DP-C2 runs on the
/// real bundled files in every CI run, not once by hand.
Set<int> mappedCodePoints(Uint8List bytes) {
  final d = ByteData.sublistView(bytes);
  final tables = d.getUint16(4);
  var cmap = -1;
  for (var i = 0; i < tables; i++) {
    final o = 12 + i * 16;
    if (String.fromCharCodes(bytes.sublist(o, o + 4)) == 'cmap') cmap = d.getUint32(o + 8);
  }
  expect(cmap, greaterThanOrEqualTo(0), reason: 'font has no cmap table');
  final result = <int>{};
  final subtables = d.getUint16(cmap + 2);
  for (var i = 0; i < subtables; i++) {
    final s = cmap + d.getUint32(cmap + 4 + i * 8 + 4);
    final format = d.getUint16(s);
    if (format == 4) {
      final segX2 = d.getUint16(s + 6);
      final ends = s + 14;
      final starts = ends + segX2 + 2;
      final deltas = starts + segX2;
      final ranges = deltas + segX2;
      for (var k = 0; k < segX2 ~/ 2; k++) {
        final end = d.getUint16(ends + k * 2), start = d.getUint16(starts + k * 2);
        if (start == 0xFFFF) continue;
        for (var c = start; c <= end; c++) {
          final ro = d.getUint16(ranges + k * 2);
          final glyph = ro == 0
              ? (c + d.getInt16(deltas + k * 2)) & 0xFFFF
              : d.getUint16(ranges + k * 2 + ro + (c - start) * 2);
          if (glyph != 0) result.add(c);
        }
      }
    } else if (format == 12) {
      final groups = d.getUint32(s + 12);
      for (var k = 0; k < groups; k++) {
        final g = s + 16 + k * 12;
        for (var c = d.getUint32(g); c <= d.getUint32(g + 4); c++) {
          result.add(c);
        }
      }
    }
  }
  return result;
}

void main() {
  // The six Macedonian letters outside basic Cyrillic, in lower and upper case.
  const macedonian = 'ѓќѕџљњЃЌЅЏЉЊ';
  const alphabet = 'абвгдѓежзѕијклљмнњопрстќуфхцчџшАБВГДЃЕЖЗЅИЈКЛЉМНЊОПРСТЌУФХЦЧЏШ';

  for (final weight in ['Regular', 'Bold']) {
    test('Nunito $weight maps the Macedonian alphabet and Latin', () {
      final cps = mappedCodePoints(File('assets/fonts/Nunito-$weight.ttf').readAsBytesSync());
      for (final ch in [...macedonian.runes, ...alphabet.runes, ...'abcxyzABCXYZ0123456789?!'.runes]) {
        expect(cps, contains(ch), reason: 'missing U+${ch.toRadixString(16)} ${String.fromCharCode(ch)}');
      }
    });
  }

  test('the font files and licence are declared in pubspec and the theme uses them', () {
    final pubspec = File('pubspec.yaml').readAsStringSync();
    for (final a in ['assets/fonts/Nunito-Regular.ttf', 'assets/fonts/Nunito-Bold.ttf', 'assets/fonts/Nunito-OFL.txt']) {
      expect(pubspec, contains(a));
      expect(File(a).existsSync(), isTrue);
    }
    expect(File('assets/fonts/Nunito-OFL.txt').readAsStringSync(), contains('SIL OPEN FONT LICENSE'));
    for (final theme in [AppTheme.kid(), AppTheme.parent()]) {
      expect(theme.textTheme.bodyLarge?.fontFamily, AppTheme.fontFamily);
      expect(theme.textTheme.bodyLarge?.fontFamilyFallback, contains('Noto Sans'));
    }
  });
}
