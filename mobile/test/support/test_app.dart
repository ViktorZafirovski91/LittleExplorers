import 'package:flutter_test/flutter_test.dart';
import 'package:little_explorers/features/learning/report_repository.dart';
import 'package:little_explorers/l10n/app_localizations.dart';
import 'package:material_ui/material_ui.dart';

/// MaterialApp with the app's localisation delegates, for widget tests that mount a single screen.
Widget testApp({required Widget home, Locale locale = const Locale('en'), TransitionBuilder? builder}) => MaterialApp(
      locale: locale,
      localizationsDelegates: [AppLocalizations.delegate, ...GlobalMaterialLocalizations.delegates],
      supportedLocales: AppLocalizations.supportedLocales,
      builder: builder,
      home: home,
    );

/// From the profiles screen: open the dashboard and pass the parent gate with the fixture PIN.
Future<void> openDashboardWithPin(WidgetTester tester) async {
  await tester.tap(find.byKey(const Key('open-dashboard')));
  await tester.pumpAndSettle();
  await tester.enterText(find.byKey(const Key('pin-field')), '4821');
  await tester.tap(find.byKey(const Key('pin-submit')));
  await tester.pumpAndSettle();
}

/// Records report submissions; the outcome is configurable.
class FakeReports implements ReportRepository {
  FakeReports([this.outcome = ReportOutcome.sent]);
  ReportOutcome outcome;
  final sent = <(String, String, ReportReason)>[];

  @override
  Future<ReportOutcome> submit(String questionId, String locale, ReportReason reason) async {
    sent.add((questionId, locale, reason));
    return outcome;
  }
}
