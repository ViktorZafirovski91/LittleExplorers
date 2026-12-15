import 'dart:io';

import 'package:flutter_test/flutter_test.dart';

void main() {
  test('main Android manifest declares INTERNET (release builds need it)', () {
    final manifest = File('android/app/src/main/AndroidManifest.xml');
    expect(manifest.existsSync(), isTrue,
        reason: 'run tests from the mobile/ directory');
    expect(
      manifest.readAsStringSync(),
      contains('<uses-permission android:name="android.permission.INTERNET"'),
    );
  });
}
