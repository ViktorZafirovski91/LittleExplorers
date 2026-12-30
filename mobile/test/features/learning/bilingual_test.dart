import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/bilingual_scope.dart';
import 'package:little_explorers/features/learning/library.dart';
import 'package:little_explorers/features/learning/question_screen.dart';
import 'package:little_explorers/l10n/app_localizations.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';

// F03-R4 bilingual view and F03-R5 in-place language switch.
const both = 'b0000000-0000-4000-8000-000000000001';
const onlyMk = 'b0000000-0000-4000-8000-000000000002';

ContentLibrary buildLibrary({String requested = 'mk'}) => ContentLibrary(requested, {
      'mk': releaseOf('mk', 1, [questionJson(both, suffix: ' MK'), questionJson(onlyMk, suffix: ' MK')]),
      'en': releaseOf('en', 1, [questionJson(both, suffix: ' EN'), questionJson('c0000000-0000-4000-8000-000000000003', suffix: ' EN')]),
    });

Future<ActivityController> open(WidgetTester tester, ContentLibrary library, String id, {bool bilingual = true}) async {
  final activity = ActivityController(FakeLearningRepository());
  await tester.pumpWidget(MaterialApp(
    locale: const Locale('en'),
    localizationsDelegates: [AppLocalizations.delegate, ...GlobalMaterialLocalizations.delegates],
    supportedLocales: AppLocalizations.supportedLocales,
    builder: (context, child) => BilingualScope(enabled: bilingual, child: child!),
    home: QuestionScreen(library: library, item: library.byId(id)!, ageBand: '5-7', activity: activity),
  ));
  await tester.pumpAndSettle();
  return activity;
}

void main() {
  group('versions (F03-R5)', () {
    final library = buildLibrary();
    test('lists every language with text for the same id, learning language first', () {
      expect(library.versions(both).map((v) => (v.language, v.isFallback)), [('mk', false), ('en', true)]);
      expect(buildLibrary(requested: 'en').versions(both).map((v) => v.language), ['en', 'mk']);
    });
    test('a question in one language has one version; unknown id has none', () {
      expect(library.versions(onlyMk).map((v) => v.language), ['mk']);
      expect(library.versions('nope'), isEmpty);
    });
    test('locked catalog entries (no text) are never offered', () {
      final lib = ContentLibrary('mk', {
        'mk': releaseOf('mk', 1, [questionJson(both, suffix: ' MK')]),
        'en': releaseOf('en', 1, [questionJson(both, locked: true, free: false)]),
      });
      expect(lib.versions(both).map((v) => v.language), ['mk']);
    });
  });

  group('question screen', () {
    testWidgets('switching language keeps the same question and revealed layers', (tester) async {
      await open(tester, buildLibrary(), both);
      expect(find.text('Title $both MK'), findsWidgets);
      await tester.tap(find.byKey(const Key('want-more')));
      await tester.pumpAndSettle();
      await tester.tap(find.descendant(of: find.byKey(const Key('language-switch')), matching: find.text('English')));
      await tester.pumpAndSettle();
      expect(find.text('Title $both EN'), findsWidgets);
      expect(find.text('Title $both MK'), findsNothing);
      expect(find.text('Mid $both EN'), findsOneWidget); // revealed layer carried over
      expect(find.byKey(const Key('fallback-label')), findsOneWidget); // English is not the learning language
      expect(find.byKey(const Key('favorite-toggle')), findsOneWidget); // same screen, same question
    });

    testWidgets('Both shows a layer stack per language; reveal and fold act on both at once', (tester) async {
      tester.view.physicalSize = const Size(900, 4000);
      tester.view.devicePixelRatio = 1.0;
      addTearDown(tester.view.reset);
      await open(tester, buildLibrary(), both);
      await tester.tap(find.descendant(of: find.byKey(const Key('language-switch')), matching: find.text('Both')));
      await tester.pumpAndSettle();
      expect(find.byKey(const Key('bilingual-mk')), findsOneWidget);
      expect(find.byKey(const Key('bilingual-en')), findsOneWidget);
      expect(find.byKey(const Key('level-picker')), findsNothing);
      expect(find.byKey(const Key('want-more')), findsOneWidget);
      expect(find.text('Kid $both MK'), findsOneWidget);
      expect(find.text('Kid $both EN'), findsOneWidget);
      expect(find.text('Mid $both MK'), findsNothing);

      await tester.tap(find.byKey(const Key('want-more')));
      await tester.pumpAndSettle();
      expect(find.text('Mid $both MK'), findsOneWidget);
      expect(find.text('Mid $both EN'), findsOneWidget);

      await tester.tap(find.descendant(of: find.byKey(const Key('bilingual-mk')), matching: find.byKey(const Key('layer-fold-1'))));
      await tester.pumpAndSettle();
      expect(find.text('Kid $both MK'), findsNothing);
      expect(find.text('Kid $both EN'), findsNothing);
    });

    testWidgets('parent setting off: no Both option, single-language switch still works (F03-R4/R5)', (tester) async {
      await open(tester, buildLibrary(), both, bilingual: false);
      final switcher = find.byKey(const Key('language-switch'));
      expect(find.descendant(of: switcher, matching: find.text('Both')), findsNothing);
      expect(find.byKey(const Key('bilingual-mk')), findsNothing);
      await tester.tap(find.descendant(of: switcher, matching: find.text('English')));
      await tester.pumpAndSettle();
      expect(find.text('Title $both EN'), findsWidgets);
      expect(find.byKey(const Key('bilingual-en')), findsNothing);
    });

    testWidgets('parent setting on (default without a scope) keeps the Both option', (tester) async {
      await open(tester, buildLibrary(), both);
      expect(find.descendant(of: find.byKey(const Key('language-switch')), matching: find.text('Both')), findsOneWidget);
    });

    testWidgets('no switch when only one language has text', (tester) async {
      await open(tester, buildLibrary(), onlyMk);
      expect(find.byKey(const Key('language-switch')), findsNothing);
      expect(find.text('Title $onlyMk MK'), findsWidgets);
    });

    testWidgets('a fallback question opened in English has no switch to unapproved text', (tester) async {
      final lib = buildLibrary();
      await open(tester, lib, 'c0000000-0000-4000-8000-000000000003');
      expect(find.byKey(const Key('language-switch')), findsNothing);
      expect(find.byKey(const Key('fallback-label')), findsOneWidget);
    });
  });
}
