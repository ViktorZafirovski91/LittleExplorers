import 'package:material_ui/material_ui.dart';

import '../../core/theme/characters.dart';
import '../../l10n/app_localizations.dart';
import '../accounts/export_screen.dart';
import '../accounts/models.dart';
import '../accounts/parent_gate.dart';
import '../accounts/profile_screens.dart';
import '../accounts/session_controller.dart';
import '../accounts/settings_screen.dart';
import '../accounts/ui_helpers.dart';
import '../language/language_ui.dart';
import '../learning/activity_controller.dart' show LoadState;
import '../learning/learning_controller.dart';
import '../learning/report_repository.dart';
import 'dashboard_builder.dart';
import 'dashboard_controller.dart';
import 'report_picker_screen.dart';

/// Parent dashboard (F05 R1, R2, R3, R6). Reached only from the profiles screen, behind the parent gate; the child never
/// sees it. Shows the signed-in family's profiles only and requests progress for those profile ids only.
class DashboardScreen extends StatefulWidget {
  const DashboardScreen({super.key, required this.session, required this.dashboard, required this.learning, this.reports, this.portal = false});
  final SessionController session;
  final DashboardController dashboard;
  final LearningController learning;

  /// Reader error reports (F02-R8); without it the cards have no "report a problem" button (F05-R5).
  final ReportRepository? reports;

  /// Web portal (ADR-0014): this is the landing screen, so there is no gate in front of it. Export, settings and profile editing
  /// stay behind the parent PIN as on the phone; titles come from the public catalog only (no premium text in the page's memory,
  /// no lock icons); the app bar carries profiles, settings and sign-out.
  final bool portal;

  @override
  State<DashboardScreen> createState() => _DashboardScreenState();
}

class _DashboardScreenState extends State<DashboardScreen> {
  @override
  void initState() {
    super.initState();
    _reload();
    // Titles and categories come from the cached release; load it if no child has opened it in this run.
    final learning = widget.learning;
    if (learning.library == null && learning.status != LearningStatus.loading) {
      learning.load(widget.session.uiLanguage, signedIn: !widget.portal);
    }
  }

  Future<void> _reload() => widget.dashboard.load([for (final p in widget.session.profiles) p.id]);

  Future<void> _push(Widget screen) async {
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => screen));
    if (mounted) await _reload(); // a profile may have been edited or deleted
  }

  /// Editing a profile (name, age band, delete) needs the parent PIN like on the profiles screen (D7).
  Future<void> _editProfile(ChildProfile p) async {
    if (!await requireParentGate(context, widget.session) || !mounted) return;
    await _push(ProfileFormScreen(controller: widget.session, existing: p));
  }

  /// Portal only: the entries that lead to export, settings and deletion sit on the landing screen, so each asks for the PIN
  /// first. Session-level rule like [requireParentGate]: no second prompt once the PIN was verified or created in this run
  /// (`pinEnsured`). With no PIN yet the dialog still opens, to create one (Settings needs it). A failed check never passes.
  Future<void> _gated(Widget screen) async {
    if (!(widget.session.pinEnsured || await showParentGate(context, widget.session)) || !mounted) return;
    await _push(screen);
  }

  /// Opens the question picker for [p]; null (button hidden) until that child's progress is loaded or when reports are off.
  VoidCallback? _reportPicker(ChildProfile p) {
    final reports = widget.reports;
    final data = widget.dashboard.dataOf(p.id);
    if (reports == null || data == null) return null;
    return () => Navigator.of(context).push(MaterialPageRoute<void>(
        builder: (_) => ReportPickerScreen(profile: p, progress: data.progress, learning: widget.learning, reports: reports)));
  }

  /// One spoken line per period switch: the chosen period, then each child's numbers (no extra live regions on the cards).
  String _periodSummary(AppLocalizations t) {
    final d = widget.dashboard;
    final period = switch (d.period) {
      DashboardPeriod.week => t.dashboardPeriodWeek,
      DashboardPeriod.month => t.dashboardPeriodMonth,
      DashboardPeriod.all => t.dashboardPeriodAll,
    };
    final parts = <String>[];
    for (final p in widget.session.profiles) {
      final data = d.dataOf(p.id);
      if (data == null) continue;
      final s = buildDashboard(progress: data.progress, favoriteIds: data.favoriteIds, library: widget.learning.library, period: d.period, now: d.now());
      parts.add('${p.displayName}: ${t.progressExplored}: ${s.explored}, ${t.progressQuizzes}: ${s.quizzes}, ${t.progressCategories}: ${s.categories}');
    }
    return [period, ...parts].join('. ');
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Semantics(header: true, child: Text(t.dashboardTitle)), actions: [
        if (widget.portal) ...[
          IconButton(
            key: const Key('portal-manage-profiles'),
            tooltip: t.portalManageProfiles,
            icon: const Icon(Icons.people),
            onPressed: () => _push(ProfilesScreen(controller: widget.session, portal: true)),
          ),
          IconButton(key: const Key('open-settings'), tooltip: t.settings, icon: const Icon(Icons.settings), onPressed: () => _gated(SettingsScreen(controller: widget.session))),
          IconButton(key: const Key('portal-sign-out'), tooltip: t.signOut, icon: const Icon(Icons.logout), onPressed: widget.session.signOut),
        ],
      ]),
      body: ListenableBuilder(
        listenable: Listenable.merge([widget.session, widget.dashboard, widget.learning]),
        builder: (context, _) {
          final dashboard = widget.dashboard;
          return ListView(padding: const EdgeInsets.all(16), children: [
            Semantics(
              container: true,
              label: t.dashboardPeriodGroup,
              liveRegion: true, // the only live region of the dashboard: a period switch is announced once, as one line
              value: _periodSummary(t),
              child: Wrap(spacing: 8, children: [
              for (final (period, label) in [
                (DashboardPeriod.week, t.dashboardPeriodWeek),
                (DashboardPeriod.month, t.dashboardPeriodMonth),
                (DashboardPeriod.all, t.dashboardPeriodAll),
              ])
                ChoiceChip(
                  key: Key('period-${period.name}'),
                  label: Text(label),
                  selected: dashboard.period == period,
                  onSelected: (_) => dashboard.period = period,
                ),
              ]),
            ),
            if (widget.session.profiles.isEmpty) Padding(padding: const EdgeInsets.all(24), child: Text(t.noProfiles)),
            for (final p in widget.session.profiles) _ChildCard(profile: p, screen: widget, onRetry: _reload, onEdit: () => _editProfile(p), onReport: _reportPicker(p), showLocks: !widget.portal),
            const SizedBox(height: 24),
            Text(t.dashboardAccountSection, style: Theme.of(context).textTheme.titleMedium),
            ListTile(
              key: const Key('dash-export'),
              leading: const Icon(Icons.download),
              title: Text(t.exportData),
              onTap: () => widget.portal ? _gated(ExportScreen(controller: widget.session)) : _push(ExportScreen(controller: widget.session)),
            ),
            ListTile(
              key: const Key('dash-language'),
              leading: const Icon(Icons.language),
              title: Text(t.appLanguage),
              subtitle: Text(languageName(t, widget.session.uiLanguage)),
              onTap: () => showLanguageDialog(context, widget.session),
            ),
            ListTile(
              key: const Key('dash-account-settings'),
              leading: const Icon(Icons.delete_forever),
              title: Text(t.dashboardAccountSettings),
              onTap: () => widget.portal ? _gated(SettingsScreen(controller: widget.session)) : _push(SettingsScreen(controller: widget.session)),
            ),
          ]);
        },
      ),
    );
  }
}

class _ChildCard extends StatelessWidget {
  const _ChildCard({required this.profile, required this.screen, required this.onRetry, required this.onEdit, this.onReport, this.showLocks = true});
  final ChildProfile profile;
  final DashboardScreen screen;
  final VoidCallback onRetry;
  final VoidCallback onEdit;
  final VoidCallback? onReport;
  final bool showLocks;

  static String _date(DateTime at) {
    final d = at.toLocal();
    return '${d.year.toString().padLeft(4, '0')}-${d.month.toString().padLeft(2, '0')}-${d.day.toString().padLeft(2, '0')}';
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    final dashboard = screen.dashboard;
    final id = profile.id;
    final data = dashboard.dataOf(id);
    final state = dashboard.stateOf(id);
    final summary = data == null
        ? null
        : buildDashboard(
            progress: data.progress,
            favoriteIds: data.favoriteIds,
            library: screen.learning.library,
            period: dashboard.period,
            now: dashboard.now(),
          );
    return Card(
      key: Key('dash-card-$id'),
      margin: const EdgeInsets.only(top: 16),
      child: Padding(
        padding: const EdgeInsets.all(16),
        // Each line is its own node: without this the whole card is read as one label and the web accessibility tree has no
        // separate text for the numbers, the lists or the live-region messages.
        child: Semantics(explicitChildNodes: true, child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Row(children: [
            AvatarView(avatar: profile.avatar, size: 44),
            const SizedBox(width: 12),
            Expanded(
              child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
                Text(profile.displayName, style: theme.textTheme.titleMedium),
                Text('${profile.ageBand} · ${languageName(t, profile.learningLanguage)}'),
              ]),
            ),
            IconButton(key: Key('dash-edit-$id'), tooltip: t.editProfile, icon: const Icon(Icons.edit), onPressed: onEdit),
          ]),
          const SizedBox(height: 8),
          if (summary == null && state == LoadState.failed) ...[
            // Appears after an async load or a retry (user action), so it is announced once; the empty state is static and is not.
            Semantics(liveRegion: true, child: Text(t.dashboardLoadFailed, key: Key('dash-failed-$id'))),
            TextButton(key: Key('dash-retry-$id'), onPressed: onRetry, child: Text(t.tryAgain)),
          ] else if (summary == null)
            Center(child: Semantics(label: t.dashboardLoading, child: CircularProgressIndicator(key: Key('dash-loading-$id'))))
          else ...[
            Text(
              summary.lastActivity == null ? t.dashboardNoActivityYet : t.dashboardLastActivity(_date(summary.lastActivity!)),
              key: Key('dash-last-$id'),
            ),
            const SizedBox(height: 8),
            if (!summary.hasActivity)
              Text(t.dashboardEmpty, key: Key('dash-empty-$id'))
            else
              Semantics(
                container: true,
                child: Wrap(spacing: 12, runSpacing: 8, children: [
                  _Stat(Key('dash-explored-$id'), t.progressExplored, summary.explored),
                  _Stat(Key('dash-quizzes-$id'), t.progressQuizzes, summary.quizzes),
                  _Stat(Key('dash-categories-$id'), t.progressCategories, summary.categories),
                ]),
              ),
            const SizedBox(height: 12),
            Text(t.dashboardRecentFavorites, style: theme.textTheme.titleSmall),
            if (summary.favorites.isEmpty && screen.learning.library != null) Text(t.dashboardNoFavorites, key: Key('dash-no-favorites-$id')),
            for (final f in summary.favorites)
              ListTile(
                key: Key('dash-fav-$id-${f.questionId}'),
                dense: true,
                contentPadding: EdgeInsets.zero,
                leading: showLocks && f.locked ? const Icon(Icons.lock_outline) : null,
                title: Text(f.title),
                subtitle: Text(languageName(t, f.language)),
              ),
            const SizedBox(height: 8),
            Text(t.dashboardRecentQuizzes, style: theme.textTheme.titleSmall),
            if (summary.recentQuizzes.isEmpty && screen.learning.library != null) Text(t.dashboardNoQuizzes, key: Key('dash-no-quizzes-$id')),
            for (final q in summary.recentQuizzes)
              ListTile(
                key: Key('dash-quiz-$id-${q.questionId}'),
                dense: true,
                contentPadding: EdgeInsets.zero,
                title: Text(q.title),
                trailing: Text(t.dashboardQuizScore(q.correct, q.total)),
              ),
            if (onReport != null)
              Align(
                alignment: AlignmentDirectional.centerStart,
                child: TextButton.icon(
                  key: Key('dash-report-$id'),
                  onPressed: onReport,
                  icon: const Icon(Icons.flag_outlined),
                  label: Text(t.reportPickerButton),
                ),
              ),
          ],
        ])),
      ),
    );
  }
}

class _Stat extends StatelessWidget {
  const _Stat(Key key, this.label, this.value) : super(key: key);
  final String label;
  final int value;

  @override
  Widget build(BuildContext context) {
    return Semantics(
      label: '$label: $value',
      excludeSemantics: true,
      child: SizedBox(
        width: 100,
        child: Column(crossAxisAlignment: CrossAxisAlignment.start, children: [
          Text('$value', style: Theme.of(context).textTheme.headlineSmall),
          Text(label, style: Theme.of(context).textTheme.bodySmall),
        ]),
      ),
    );
  }
}
