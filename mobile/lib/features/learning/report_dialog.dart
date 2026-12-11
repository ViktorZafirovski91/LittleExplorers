import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import 'report_repository.dart';

String reportReasonLabel(AppLocalizations t, ReportReason reason) => switch (reason) {
      ReportReason.wrongFact => t.reportReasonWrongFact,
      ReportReason.unclear => t.reportReasonUnclear,
      ReportReason.typoTranslation => t.reportReasonTypo,
      ReportReason.quizWrong => t.reportReasonQuiz,
      ReportReason.inappropriate => t.reportReasonInappropriate,
      ReportReason.other => t.reportReasonOther,
    };

/// Lets the child pick one fixed reason (no typing), sends the report and confirms in a snack bar. No retry, nothing stored.
Future<void> reportProblem(BuildContext context, ReportRepository reports, {required String questionId, required String locale}) async {
  final reason = await showDialog<ReportReason>(
    context: context,
    builder: (context) {
      final t = AppLocalizations.of(context)!;
      return SimpleDialog(
        key: const Key('report-dialog'),
        title: Text(t.reportTitle),
        children: [
          for (final r in ReportReason.values)
            SimpleDialogOption(
              key: Key('report-reason-${r.code}'),
              onPressed: () => Navigator.of(context).pop(r),
              child: Text(reportReasonLabel(t, r)),
            ),
        ],
      );
    },
  );
  if (reason == null || !context.mounted) return;
  final t = AppLocalizations.of(context)!;
  final messenger = ScaffoldMessenger.of(context);
  final outcome = await reports.submit(questionId, locale, reason);
  final message = switch (outcome) {
    ReportOutcome.sent => t.reportSent,
    ReportOutcome.rateLimited => t.reportRateLimited,
    ReportOutcome.notFound || ReportOutcome.failed => t.reportFailed,
  };
  messenger
    ..hideCurrentSnackBar()
    ..showSnackBar(SnackBar(content: Text(message)));
}
