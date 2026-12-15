import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../accounts/models.dart';
import '../learning/activity_models.dart';
import '../learning/learning_controller.dart';
import '../learning/report_dialog.dart';
import '../learning/report_repository.dart';
import 'report_picker_builder.dart';

/// "Report a problem with a question" for one child (F05-R5, R5_REPORT_PICKER_PROPOSAL.md). Reached only from the dashboard,
/// which is behind the parent gate. Lists the questions this child opened, newest first (50, search reaches all), then reuses
/// the reader's fixed-reason dialog and the anonymous report call: no profile, device or user id goes with the report.
/// Nothing is stored: the "reported" tick lives in this widget for this visit only, and the search text never leaves it.
class ReportPickerScreen extends StatefulWidget {
  const ReportPickerScreen({super.key, required this.profile, required this.progress, required this.learning, required this.reports});
  final ChildProfile profile;
  final Progress progress;
  final LearningController learning;
  final ReportRepository reports;

  @override
  State<ReportPickerScreen> createState() => _ReportPickerScreenState();
}

class _ReportPickerScreenState extends State<ReportPickerScreen> {
  final _search = TextEditingController();
  final _reported = <String>{};

  @override
  void dispose() {
    _search.dispose();
    super.dispose();
  }

  static String _date(DateTime at) {
    final d = at.toLocal();
    return '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
  }

  Future<void> _report(ReportableQuestion q) async {
    final outcome = await reportProblem(context, widget.reports, questionId: q.questionId, locale: q.locale);
    if (outcome == ReportOutcome.sent && mounted) setState(() => _reported.add(q.questionId));
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text('${t.reportPickerTitle}: ${widget.profile.displayName}')),
      body: ListenableBuilder(
        listenable: widget.learning,
        builder: (context, _) {
          final library = widget.learning.library;
          if (library == null) {
            return widget.learning.status == LearningStatus.loading
                ? const Center(child: CircularProgressIndicator(key: Key('report-picker-loading')))
                : Padding(padding: const EdgeInsets.all(24), child: Text(t.reportPickerUnavailable, key: const Key('report-picker-unavailable')));
          }
          final all = reportableQuestions(progress: widget.progress, library: library, learningLocale: widget.profile.learningLanguage);
          if (all.isEmpty) {
            return Padding(padding: const EdgeInsets.all(24), child: Text(t.reportPickerEmpty, key: const Key('report-picker-empty')));
          }
          final shown = filterReportable(all, _search.text);
          return Column(children: [
            Padding(
              padding: const EdgeInsets.all(16),
              child: TextField(
                key: const Key('report-picker-search'),
                controller: _search,
                autocorrect: false,
                enableSuggestions: false,
                enableIMEPersonalizedLearning: false,
                decoration: InputDecoration(hintText: t.reportPickerSearchHint, prefixIcon: const Icon(Icons.search)),
                onChanged: (_) => setState(() {}),
              ),
            ),
            Expanded(
              child: shown.isEmpty
                  ? Padding(padding: const EdgeInsets.all(24), child: Text(t.reportPickerNoMatch, key: const Key('report-picker-no-match')))
                  : ListView(children: [
                      for (final q in shown)
                        ListTile(
                          key: Key('report-q-${q.questionId}'),
                          title: Text(q.title),
                          subtitle: q.lastOpenedAt == null ? null : Text(t.reportPickerLastOpened(_date(q.lastOpenedAt!))),
                          trailing: _reported.contains(q.questionId)
                              ? Tooltip(message: t.reportPickerReported, child: Icon(Icons.check_circle, key: Key('report-done-${q.questionId}')))
                              : const Icon(Icons.flag_outlined),
                          onTap: () => _report(q),
                        ),
                    ]),
            ),
          ]);
        },
      ),
    );
  }
}
