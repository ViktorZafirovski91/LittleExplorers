import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/theme/design_tokens.dart';
import 'package:little_explorers/core/theme/kid_widgets.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import 'learning_flow_test.dart' show openChildHome;

void main() {
  test('text on every category accent reaches AA', () {
    for (final c in Tokens.categoryAccents) {
      expect(contrastRatio(onAccent(c), c), greaterThanOrEqualTo(4.5));
    }
  });

  testWidgets('TileGrid uses 2, 3 and 4 columns by width', (tester) async {
    Future<double> tileWidth(double w) async {
      tester.view.physicalSize = const Size(1200, 800);
      tester.view.devicePixelRatio = 1;
      addTearDown(tester.view.reset);
      await tester.pumpWidget(MaterialApp(
        home: Center(child: SizedBox(width: w, child: TileGrid(children: List.generate(4, (i) => Text('t$i', key: Key('t$i')))))),
      ));
      return tester.getSize(find.byKey(const Key('t0'))).width;
    }

    expect(await tileWidth(400), closeTo((400 - 12) / 2, 0.1));
    expect(await tileWidth(700), closeTo((700 - 24) / 3, 0.1));
    expect(await tileWidth(1000), closeTo((1000 - 36) / 4, 0.1));
  });

  testWidgets('TileGrid uses one column at 200 percent text on a phone', (tester) async {
    await tester.pumpWidget(MaterialApp(
      builder: (c, child) => MediaQuery(data: MediaQuery.of(c).copyWith(textScaler: const TextScaler.linear(2)), child: child!),
      home: Center(child: SizedBox(width: 400, child: TileGrid(children: const [Text('a', key: Key('t0')), Text('b')]))),
    ));
    expect(tester.getSize(find.byKey(const Key('t0'))).width, 400);
  });

  testWidgets('StarRow draws one icon per question and fills the earned ones', (tester) async {
    await tester.pumpWidget(const MaterialApp(home: Scaffold(body: StarRow(earned: 2, total: 3))));
    expect(find.byIcon(Icons.star_rounded), findsNWidgets(2));
    expect(find.byIcon(Icons.star_border_rounded), findsOneWidget);
  });

  group('no overflow on a small phone with 200 percent text', () {
    FakeContentRepository content() => FakeContentRepository(releases: {
          'mk': releaseOf('mk', 1, [questionJson('q1', tags: ['space'], quiz: threeItemQuiz())]),
        });

    testWidgets('child home with category tiles', (tester) async {
      tester.view.physicalSize = const Size(320, 568);
      tester.view.devicePixelRatio = 1;
      tester.platformDispatcher.textScaleFactorTestValue = 2;
      addTearDown(tester.view.reset);
      addTearDown(tester.platformDispatcher.clearAllTestValues);
      await openChildHome(tester, content());
      await tester.scrollUntilVisible(find.byKey(const Key('category-c1')), 200, scrollable: find.byType(Scrollable).first);
      expect(find.byKey(const Key('category-c1')), findsOneWidget);
      expect(tester.takeException(), isNull);
    });
  });
}
