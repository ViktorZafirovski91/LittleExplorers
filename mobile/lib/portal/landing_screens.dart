import 'package:material_ui/material_ui.dart';

import '../features/accounts/models.dart';
import '../features/accounts/session_controller.dart';
import '../features/accounts/ui_helpers.dart';
import '../core/ui/notes.dart';
import '../l10n/app_localizations.dart';

void _goHome(BuildContext context) => Navigator.of(context).pushNamedAndRemoveUntil('/', (_) => false);

/// Target of the confirmation email link: reads userId and token from the link, confirms, shows the result.
/// A reload of the page repeats the call; the server then answers "failed" because the token is used up (shown as such).
class ConfirmEmailLandingScreen extends StatefulWidget {
  const ConfirmEmailLandingScreen({super.key, required this.controller, required this.userId, required this.token});
  final SessionController controller;
  final String? userId;
  final String? token;

  @override
  State<ConfirmEmailLandingScreen> createState() => _ConfirmEmailLandingScreenState();
}

enum _Step { working, done, failed, incomplete }

class _ConfirmEmailLandingScreenState extends State<ConfirmEmailLandingScreen> {
  late _Step _step = _complete ? _Step.working : _Step.incomplete;
  bool get _complete => (widget.userId ?? '').isNotEmpty && (widget.token ?? '').isNotEmpty;

  @override
  void initState() {
    super.initState();
    if (_complete) _confirm();
  }

  Future<void> _confirm() async {
    try {
      await widget.controller.repository.confirmEmail(userId: widget.userId!, code: widget.token!);
      if (mounted) setState(() => _step = _Step.done);
    } on ApiException {
      if (mounted) setState(() => _step = _Step.failed);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final theme = Theme.of(context);
    return Scaffold(
      appBar: AppBar(title: Text(t.appTitle)),
      body: ListView(padding: const EdgeInsets.all(24), children: [
        switch (_step) {
          _Step.working => Row(children: [
              const SizedBox(height: 24, width: 24, child: CircularProgressIndicator(strokeWidth: 2)),
              const SizedBox(width: 16),
              Expanded(child: Semantics(liveRegion: true, child: Text(t.confirmingEmail, key: const Key('confirm-working')))),
            ]),
          _Step.done => Semantics(liveRegion: true, child: Text(t.confirmedMessage, key: const Key('confirm-done'), style: theme.textTheme.titleMedium)),
          _Step.failed => Semantics(liveRegion: true, child: Text(t.confirmFailed, key: const Key('confirm-failed'), style: TextStyle(color: theme.colorScheme.error))),
          _Step.incomplete => Semantics(liveRegion: true, child: Text(t.linkIncomplete, key: const Key('confirm-incomplete'), style: TextStyle(color: theme.colorScheme.error))),
        },
        const SizedBox(height: 24),
        if (_step != _Step.working) FilledButton(key: const Key('landing-home'), autofocus: true, onPressed: () => _goHome(context), child: Text(t.goToSignIn)),
      ]),
    );
  }
}

/// Target of the password-reset email link: new password form for the email and token carried by the link.
class ResetPasswordLandingScreen extends StatefulWidget {
  const ResetPasswordLandingScreen({super.key, required this.controller, required this.email, required this.token});
  final SessionController controller;
  final String? email;
  final String? token;

  @override
  State<ResetPasswordLandingScreen> createState() => _ResetPasswordLandingScreenState();
}

class _ResetPasswordLandingScreenState extends State<ResetPasswordLandingScreen> with ClearSecretsOnLeave {
  final _password = TextEditingController();
  bool _busy = false;
  bool _done = false;
  String? _error;

  bool get _complete => (widget.email ?? '').isNotEmpty && (widget.token ?? '').isNotEmpty;

  @override
  List<TextEditingController> get secretControllers => [_password];

  @override
  void dispose() {
    clearSecrets();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    if (_busy || _password.text.isEmpty) return;
    final t = AppLocalizations.of(context)!;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.controller.repository.resetPassword(email: widget.email!, code: widget.token!, newPassword: _password.text);
      if (mounted) {
        clearSecrets();
        setState(() => _done = true);
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.failure == ApiFailure.network || e.failure == ApiFailure.rateLimited ? errorText(t, e) : t.resetFailed);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final errorColor = Theme.of(context).colorScheme.error;
    return Scaffold(
      appBar: AppBar(title: Text(t.resetPassword)),
      body: AutofillGroup(
        child: ListView(padding: const EdgeInsets.all(24), children: [
        if (!_complete)
          Semantics(liveRegion: true, child: Text(t.linkIncomplete, key: const Key('reset-incomplete'), style: TextStyle(color: errorColor)))
        else if (_done)
          Semantics(liveRegion: true, child: Text(t.passwordResetDone, key: const Key('reset-done')))
        else ...[
          Text(t.resetLinkIntro(widget.email!)),
          TextField(
            key: const Key('reset-password'),
            controller: _password,
            obscureText: true,
            autofocus: true,
            autofillHints: const [AutofillHints.newPassword],
            textInputAction: TextInputAction.done,
            onSubmitted: (_) => _submit(),
            decoration: InputDecoration(labelText: t.newPassword, helperText: t.passwordHelp, helperMaxLines: 2),
          ),
          if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Semantics(liveRegion: true, child: Text(_error!, key: const Key('reset-error'), style: TextStyle(color: errorColor)))),
          const SizedBox(height: 12),
          FilledButton(key: const Key('reset-submit'), onPressed: _busy ? null : _submit, child: Text(t.resetPassword)),
        ],
        const SizedBox(height: 24),
        if (!_complete || _done) FilledButton(key: const Key('landing-home'), onPressed: () => _goHome(context), child: Text(t.goToSignIn)) else TextButton(key: const Key('landing-home'), onPressed: () => _goHome(context), child: Text(t.goToSignIn)),
      ]),
      ),
    );
  }
}
