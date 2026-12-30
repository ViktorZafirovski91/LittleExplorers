import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/core/locale_store.dart';
import 'package:little_explorers/features/accounts/models.dart';
import 'package:little_explorers/features/accounts/session_controller.dart';
import 'package:little_explorers/features/learning/activity_controller.dart';
import 'package:little_explorers/features/learning/content_repository.dart';
import 'package:little_explorers/features/learning/learning_controller.dart';
import 'package:little_explorers/main.dart';
import 'package:material_ui/material_ui.dart';

import '../../support/content_fixtures.dart';
import '../../support/fake_learning.dart';
import '../../support/fake_repository.dart';

Future<FakeContentRepository> openChildHome(
  WidgetTester tester,
  FakeContentRepository content, {
  String ageBand = '5-7',
  String learning = 'mk',
  Locale locale = const Locale('en'),
  FakeLearningRepository? learningApi,
  DateTime Function()? now,
}) async {
  final repo = FakeAccountsRepository(pin: '4821', signedIn: true);
  repo.profiles.add(ChildProfile(id: 'p1', displayName: 'Sunny', avatar: 'fox', ageBand: ageBand, appLanguage: 'mk', learningLanguage: learning));
  final session = SessionController(repo, localeStore: MemoryLocaleStore('en'));
  await session.start();
  session.pinEnsured = true;
  session.enterChildMode(session.profiles.first);
  await tester.pumpWidget(WhyApp(controller: session, learning: LearningController(content, now: now), activity: ActivityController(learningApi ?? FakeLearningRepository()), locale: locale));
  await tester.pumpAndSettle();
  return content;
}

final library = {
  'mk': releaseOf('mk', 1, [
    questionJson('q1', tags: ['moon'], suffix: ' MK'),
    questionJson('q2', tags: ['moon'], suffix: ' MK'),
    questionJson('q3', free: false, locked: true, suffix: ' MK'),
    questionJson('q4', suffix: ' MK'),
  ]),
};

void main() {
  resetTests();
  testWidgets('categories list with counts; a category opens its questions', (tester) async {
    await openChildHome(tester, FakeContentRepository(releases: library));

    expect(find.text('Hello, Sunny!'), findsOneWidget);
    expect(find.text('Space mk'), findsOneWidget);
    expect(find.text('4 questions'), findsOneWidget);

    await tester.tap(find.byKey(const Key('category-c1')));
    await tester.pumpAndSettle();
    expect(find.text('Title q1 MK'), findsOneWidget);
    expect(find.text('Title q3 MK'), findsOneWidget); // locked: title only
  });

  Future<void> openQ1(WidgetTester tester, String ageBand) async {
    await openChildHome(tester, FakeContentRepository(releases: library), ageBand: ageBand);
    await tester.tap(find.byKey(const Key('category-c1')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('question-q1')));
    await tester.pumpAndSettle();
  }

  testWidgets('a 6-year-old sees short answer, layer 1 only and sources; no age picker (F04 acc. 1, ADR-0011)', (tester) async {
    await openQ1(tester, '5-7');
    expect(find.byKey(const Key('level-picker')), findsNothing);
    expect(find.byKey(const Key('layer-text-1')), findsOneWidget);
    expect(find.text('Kid q1 MK'), findsOneWidget);
    expect(find.text('The simple story'), findsOneWidget);
    expect(find.text('Short q1 MK'), findsOneWidget);
    expect(find.text('Source q1'), findsOneWidget);
    expect(find.text('Mid q1 MK'), findsNothing);
    expect(find.byKey(const Key('fallback-label')), findsNothing);
  });

  testWidgets('"Want to know even more?" reveals one layer at a time up to three, then disappears', (tester) async {
    final semantics = tester.ensureSemantics();
    await openQ1(tester, '5-7');
    await tester.tap(find.byKey(const Key('want-more')));
    await tester.pumpAndSettle();
    expect(find.text('Kid q1 MK'), findsOneWidget);
    expect(find.text('Mid q1 MK'), findsOneWidget);
    expect(find.text('Teen q1 MK'), findsNothing);
    expect(find.bySemanticsLabel(RegExp(r'Layer 2 of 3:\s*A bit deeper')), findsOneWidget);
    await tester.tap(find.byKey(const Key('want-more')));
    await tester.pumpAndSettle();
    expect(find.text('Teen q1 MK'), findsOneWidget);
    expect(find.text('The big picture'), findsOneWidget);
    expect(find.byKey(const Key('want-more')), findsNothing);
    semantics.dispose();
  });

  testWidgets('an 8-year-old sees layers 1 and 2 and can reveal the third', (tester) async {
    await openQ1(tester, '8-10');
    expect(find.text('Kid q1 MK'), findsOneWidget);
    expect(find.text('Mid q1 MK'), findsOneWidget);
    expect(find.text('Teen q1 MK'), findsNothing);
    await tester.tap(find.byKey(const Key('want-more')));
    await tester.pumpAndSettle();
    expect(find.text('Teen q1 MK'), findsOneWidget);
  });

  testWidgets('an 11-year-old sees all three layers and no reveal button', (tester) async {
    await openQ1(tester, '11-12');
    for (final t in ['Kid q1 MK', 'Mid q1 MK', 'Teen q1 MK']) {
      expect(find.text(t), findsOneWidget);
    }
    expect(find.byKey(const Key('want-more')), findsNothing);
  });

  testWidgets('a layer can be folded with its button and opened again', (tester) async {
    await openQ1(tester, '8-10');
    await tester.tap(find.byKey(const Key('layer-fold-1')));
    await tester.pumpAndSettle();
    expect(find.text('Kid q1 MK'), findsNothing);
    expect(find.text('Mid q1 MK'), findsOneWidget);
    expect(find.text('Show'), findsOneWidget);
    await tester.tap(find.byKey(const Key('layer-fold-1')));
    await tester.pumpAndSettle();
    expect(find.text('Kid q1 MK'), findsOneWidget);
  });

  testWidgets('a release with only legacy levels still shows the stack', (tester) async {
    final legacy = {
      'mk': releaseOf('mk', 1, [questionJson('q1', suffix: ' MK', legacyLevelsOnly: true)]),
    };
    await openChildHome(tester, FakeContentRepository(releases: legacy), ageBand: '11-12');
    await tester.tap(find.byKey(const Key('category-c1')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('question-q1')));
    await tester.pumpAndSettle();
    for (final t in ['Kid q1 MK', 'Mid q1 MK', 'Teen q1 MK']) {
      expect(find.text(t), findsOneWidget);
    }
  });

  testWidgets('related questions are listed and open the other question', (tester) async {
    await openChildHome(tester, FakeContentRepository(releases: library));
    await tester.tap(find.byKey(const Key('category-c1')));
    await tester.pumpAndSettle();
    await tester.tap(find.byKey(const Key('question-q1')));
    await tester.pumpAndSettle();

    await tester.scrollUntilVisible(find.byKey(const Key('question-q2')), 200);
    await tester.tap(find.byKey(const Key('question-q2')));
    await tester.pumpAndSettle();
    expect(find.text('Short q2 MK'), findsOneWidget);
  });

  testWidgets('locked premium question: title only, placeholder prompt, no purchase action, text never shown (F04-R9)', (tester) async {
    await openChildHome(tester, FakeContentRepository(releases: library));
    await tester.tap(find.byKey(const Key('category-c1')));
    await tester.pumpAndSettle();

    expect(find.byIcon(Icons.lock_outline), findsOneWidget);
    await tester.tap(find.byKey(const Key('question-q3')));
    await tester.pumpAndSettle();

    expect(find.byKey(const Key('locked-prompt')), findsOneWidget);
    expect(find.text('Premium question'), findsOneWidget);
    expect(find.textContaining('Ask a grown-up'), findsOneWidget);
    expect(find.byType(FilledButton), findsNothing); // no purchase action in child mode
    expect(find.text('Short q3 MK'), findsNothing); // question screen did not open
    await tester.tap(find.text('OK'));
    await tester.pumpAndSettle();
    expect(find.byKey(const Key('locked-prompt')), findsNothing);
  });

  testWidgets('a question missing in the learning language opens in the fallback with the label (F04 acc. 2)', (tester) async {
    final both = {
      'en': releaseOf('en', 1, [questionJson('q1', suffix: ' EN')]),
      'mk': releaseOf('mk', 1, [questionJson('q1', suffix: ' MK'), questionJson('q4', suffix: ' MK')]),
    };
    await openChildHome(tester, FakeContentRepository(releases: both), learning: 'en');
    await tester.tap(find.byKey(const Key('category-c1')));
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('question-q1')));
    await tester.pumpAndSettle();
    expect(find.text('Short q1 EN'), findsOneWidget);
    expect(find.byKey(const Key('fallback-label')), findsNothing);
    await tester.pageBack();
    await tester.pumpAndSettle();

    await tester.tap(find.byKey(const Key('question-q4')));
    await tester.pumpAndSettle();
    expect(find.text('Short q4 MK'), findsOneWidget);
    expect(find.byKey(const Key('fallback-label')), findsOneWidget);
    expect(find.textContaining('Македонски'), findsOneWidget);
  });

  testWidgets('first launch offline shows the connect-once state and Try again loads when back online', (tester) async {
    final content = _SwitchableContent();
    await openChildHome(tester, content);
    expect(find.byKey(const Key('load-problem')), findsOneWidget);
    expect(find.text('Connect to the internet once so the questions can load.'), findsOneWidget);

    content.online = true;
    await tester.tap(find.byKey(const Key('load-retry')));
    await tester.pumpAndSettle();
    expect(find.text('Space mk'), findsOneWidget);
  });

  testWidgets('a missing release that is not an offline problem shows the generic load error', (tester) async {
    await openChildHome(tester, FakeContentRepository(failure: ContentFailure.unavailable));
    expect(find.text('The questions could not be loaded right now.'), findsOneWidget);
  });

  testWidgets('Macedonian UI strings', (tester) async {
    await openChildHome(tester, FakeContentRepository(releases: library), locale: const Locale('mk'));
    expect(find.text('Што сакаш да истражуваш?'), findsOneWidget);
    expect(find.text('4 прашања'), findsOneWidget);
  });

  test('the release stays pinned: loading again without refresh does not reload', () async {
    final content = FakeContentRepository(releases: library);
    final controller = LearningController(content);
    await controller.load('mk', signedIn: true);
    await controller.load('mk', signedIn: true);
    expect(content.loads.where((l) => l.startsWith('mk')), ['mk']);
    await controller.load('mk', signedIn: true, refresh: true);
    expect(content.loads.where((l) => l.startsWith('mk')), ['mk', 'mk refresh']);
  });
}

class _SwitchableContent extends FakeContentRepository {
  _SwitchableContent() : super(releases: library);
  bool online = false;

  @override
  Future<LoadedRelease> loadRelease(String language, {required bool signedIn, bool refresh = false}) =>
      online ? super.loadRelease(language, signedIn: signedIn, refresh: refresh) : throw const ContentException(ContentFailure.offline);
}

void resetTests() {
  test('reset forgets the library so a later load fetches again (sign-out)', () async {
    final content = FakeContentRepository(releases: library);
    final controller = LearningController(content);
    await controller.load('mk', signedIn: true);
    expect(controller.library, isNotNull);
    controller.reset();
    expect(controller.library, isNull);
    await controller.load('mk', signedIn: true);
    expect(content.loads.where((l) => l.startsWith('mk')).length, 2);
  });

  test('a failed refresh keeps the old library and flags it', () async {
    final content = _SwitchableContent()..online = true;
    final controller = LearningController(content);
    await controller.load('mk', signedIn: true);
    content.online = false;
    await controller.load('mk', signedIn: true, refresh: true);
    expect(controller.library, isNotNull);
    expect(controller.refreshFailed, isTrue);
    expect(controller.status, LearningStatus.ready);
  });
}
