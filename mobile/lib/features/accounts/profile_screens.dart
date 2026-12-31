import 'package:material_ui/material_ui.dart';

import '../../core/theme/characters.dart';
import '../../l10n/app_localizations.dart';
import '../../core/theme/design_tokens.dart';
import '../dashboard/dashboard_controller.dart';
import '../dashboard/dashboard_screen.dart';
import '../learning/learning_controller.dart';
import '../learning/report_repository.dart';
import 'models.dart';
import 'parent_gate.dart';
import 'session_controller.dart';
import 'settings_screen.dart';
import 'ui_helpers.dart';
import '../../core/ui/notes.dart';

class ProfilesScreen extends StatelessWidget {
  const ProfilesScreen({super.key, required this.controller, this.dashboard, this.learning, this.reports, this.portal = false});
  final SessionController controller;

  /// Parent dashboard (F05); the entry button appears only when both are given.
  final DashboardController? dashboard;
  final LearningController? learning;

  /// Lets the dashboard offer "report a problem with a question" (F05-R5); null hides it.
  final ReportRepository? reports;

  /// Web portal: no child mode; a profile tile opens the editor instead.
  final bool portal;

  Future<void> _edit(BuildContext context, ChildProfile p) async {
    if (!await requireParentGate(context, controller) || !context.mounted) return;
    await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => ProfileFormScreen(controller: controller, existing: p)));
  }

  Widget _profilesBody(BuildContext context, AppLocalizations t) => controller.profiles.isEmpty
        ? Center(child: Padding(padding: const EdgeInsets.all(Tokens.space4), child: Column(mainAxisSize: MainAxisSize.min, children: [
            Text(t.noProfiles, textAlign: TextAlign.center),
            if (portal) ...[const SizedBox(height: Tokens.space3), Text(t.portalChildNote, key: const Key('portal-child-note'), textAlign: TextAlign.center)],
          ])))
        : ListView(padding: const EdgeInsets.fromLTRB(Tokens.space4, Tokens.space4, Tokens.space4, 96), children: [
            if (portal) Padding(padding: const EdgeInsets.only(bottom: Tokens.space3), child: Text(t.portalChildNote, key: const Key('portal-child-note'))),
            for (final p in controller.profiles)
              Padding(
                padding: const EdgeInsets.only(bottom: Tokens.space3),
                child: Card(
                  clipBehavior: Clip.antiAlias,
                  child: ListTile(
                    key: Key('profile-${p.displayName}'),
                    minTileHeight: Tokens.tapKidLarge + Tokens.space4,
                    contentPadding: const EdgeInsetsDirectional.only(start: Tokens.space4, end: Tokens.space2),
                    leading: AvatarView(avatar: p.avatar, size: 64),
                    title: Text(p.displayName, style: Theme.of(context).textTheme.titleLarge),
                    subtitle: Text('${p.ageBand} · ${languageName(t, p.learningLanguage)}'),
                    onTap: portal ? () => _edit(context, p) : () async {
                      // First time in this run: make sure a PIN exists (or is verified) so the child can't set one later.
                      if (controller.pinEnsured || await showParentGate(context, controller)) controller.enterChildMode(p);
                    },
                    trailing: IconButton(
                      tooltip: t.editProfile,
                      icon: const Icon(Icons.edit),
                      onPressed: () => _edit(context, p),
                    ),
                  ),
                ),
              ),
          ]);

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.profilesTitle), actions: [
        if (dashboard != null && learning != null && !portal)
          IconButton(
            key: const Key('open-dashboard'),
            tooltip: t.dashboardTitle,
            icon: const Icon(Icons.insights),
            onPressed: () async {
              if (await showParentGate(context, controller) && context.mounted) {
                await Navigator.of(context).push(MaterialPageRoute<void>(
                    builder: (_) => DashboardScreen(session: controller, dashboard: dashboard!, learning: learning!, reports: reports)));
              }
            },
          ),
        if (portal)
          IconButton(key: const Key('portal-sign-out'), tooltip: t.signOut, icon: const Icon(Icons.logout), onPressed: controller.signOut),
        IconButton(
          key: const Key('open-settings'),
          tooltip: t.settings,
          icon: const Icon(Icons.settings),
          onPressed: () async {
            if (await showParentGate(context, controller) && context.mounted) {
              await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => SettingsScreen(controller: controller)));
            }
          },
        ),
      ]),
      body: ListenableBuilder(
        listenable: controller,
        builder: (context, _) => _profilesBody(context, t),
      ),
      floatingActionButton: FloatingActionButton.extended(
        key: const Key('add-profile'),
        onPressed: () async {
          if (!await requireParentGate(context, controller) || !context.mounted) return;
          await Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => ProfileFormScreen(controller: controller)));
        },
        icon: const Icon(Icons.add),
        label: Text(t.addProfile),
      ),
    );
  }
}

class ProfileFormScreen extends StatefulWidget {
  const ProfileFormScreen({super.key, required this.controller, this.existing});
  final SessionController controller;
  final ChildProfile? existing;

  @override
  State<ProfileFormScreen> createState() => _ProfileFormScreenState();
}

class _ProfileFormScreenState extends State<ProfileFormScreen> {
  final _formKey = GlobalKey<FormState>();
  late final _name = TextEditingController(text: widget.existing?.displayName ?? '');
  late String _avatar = widget.existing?.avatar ?? avatars.first;
  late String _age = widget.existing?.ageBand ?? ageBands.first;
  late String _appLang = widget.existing?.appLanguage ?? widget.controller.appLanguageChoice ?? widget.controller.deviceLanguage;
  late String _learnLang = widget.existing?.learningLanguage ?? _appLang;
  bool _busy = false;

  @override
  void dispose() {
    _name.dispose();
    super.dispose();
  }

  Future<void> _save() async {
    if (!_formKey.currentState!.validate()) return;
    setState(() => _busy = true);
    try {
      await widget.controller.saveProfile(
        ProfileDraft(displayName: _name.text.trim(), avatar: _avatar, ageBand: _age, appLanguage: _appLang, learningLanguage: _learnLang),
        id: widget.existing?.id,
      );
      if (mounted) Navigator.of(context).pop();
    } on ApiException catch (e) {
      if (mounted) showError(context, e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _delete() async {
    final t = AppLocalizations.of(context)!;
    // Already passed when the form was opened; asked again only if the PIN was set meanwhile or the session was reset.
    if (!await requireParentGate(context, widget.controller) || !mounted) return;
    final ok = await showDialog<bool>(
      context: context,
      builder: (c) => AlertDialog(
        title: Text(t.deleteProfileConfirm),
        actions: [
          TextButton(onPressed: () => Navigator.of(c).pop(false), child: Text(t.cancel)),
          FilledButton(key: const Key('confirm-delete-profile'), onPressed: () => Navigator.of(c).pop(true), child: Text(t.delete)),
        ],
      ),
    );
    if (ok != true) return;
    try {
      await widget.controller.deleteProfile(widget.existing!.id);
      if (mounted) Navigator.of(context).pop();
    } on ApiException catch (e) {
      if (mounted) showError(context, e);
    }
  }

  DropdownButtonFormField<String> _dropdown(String label, String value, List<String> items, ValueChanged<String> onChanged,
          {String Function(String)? text, Key? key}) =>
      DropdownButtonFormField<String>(
        key: key,
        initialValue: value,
        decoration: InputDecoration(labelText: label),
        items: [for (final i in items) DropdownMenuItem(value: i, child: Text(text?.call(i) ?? i))],
        onChanged: (v) => onChanged(v ?? value),
      );

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(widget.existing == null ? t.addProfile : t.editProfile), actions: [
        if (widget.existing != null) IconButton(tooltip: t.deleteProfile, icon: const Icon(Icons.delete), onPressed: _delete),
      ]),
      body: Form(
        key: _formKey,
        child: ListView(padding: const EdgeInsets.all(24), children: [
          TextFormField(
            key: const Key('profile-name'),
            controller: _name,
            maxLength: 20,
            decoration: InputDecoration(labelText: t.displayName, helperText: t.displayNameHelp),
            validator: (v) => (v == null || v.trim().isEmpty) ? t.fieldRequired : null,
          ),
          Text(t.avatar),
          const SizedBox(height: Tokens.space2),
          Wrap(spacing: Tokens.space3, runSpacing: Tokens.space3, children: [
            for (final a in avatars)
              AvatarChoice(
                key: Key('avatar-$a'),
                avatar: a,
                name: avatarName(t, a),
                selected: _avatar == a,
                onTap: () => setState(() => _avatar = a),
              ),
          ]),
          _dropdown(t.ageBand, _age, ageBands, (v) => setState(() => _age = v)),
          _dropdown(t.appLanguage, _appLang, supportedLanguages, (v) => setState(() => _appLang = v), text: (c) => languageName(t, c)),
          _dropdown(t.learningLanguage, _learnLang, supportedLanguages, (v) => setState(() => _learnLang = v), text: (c) => languageName(t, c)),
          const SizedBox(height: 24),
          FilledButton(key: const Key('profile-save'), onPressed: _busy ? null : _save, child: Text(t.save)),
        ]),
      ),
    );
  }
}
