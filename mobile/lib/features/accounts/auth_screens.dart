import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import '../language/language_ui.dart';
import 'models.dart';
import 'session_controller.dart';
import 'ui_helpers.dart';
import '../../core/ui/notes.dart';

/// Version of the terms/privacy text the parent agrees to; stored with the consent record (F01-R7).
const policyVersion = '2026-12';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> with ClearSecretsOnLeave {
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  List<TextEditingController> get secretControllers => [_password];

  @override
  void dispose() {
    discardAutofillIfOpen();
    clearSecrets();
    _email.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _submit() async {
    final t = AppLocalizations.of(context)!;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.controller.signIn(_email.text.trim(), _password.text);
      finishAutofill(save: true); // before clearing, so the password manager still sees the credentials
      if (mounted) clearSecrets();
    } on ApiException catch (e) {
      finishAutofill(save: false);
      if (mounted) setState(() => _error = e.failure == ApiFailure.unauthorized ? t.signInFailed : errorText(t, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.appTitle), actions: [
        IconButton(
          key: const Key('login-language'),
          tooltip: t.appLanguage,
          icon: const Icon(Icons.language),
          onPressed: () => showLanguageDialog(context, widget.controller),
        ),
      ]),
      body: AutofillGroup(
        child: ListView(padding: const EdgeInsets.all(24), children: [
        Text(t.tagline, style: Theme.of(context).textTheme.titleMedium),
        const SizedBox(height: 24),
        TextField(
          key: const Key('login-email'),
          controller: _email,
          keyboardType: TextInputType.emailAddress,
          autofillHints: const [AutofillHints.email],
          decoration: InputDecoration(labelText: t.email),
        ),
        TextField(
          key: const Key('login-password'),
          controller: _password,
          obscureText: true,
          autofillHints: const [AutofillHints.password],
          textInputAction: TextInputAction.done,
          onSubmitted: (_) => _busy ? null : _submit(),
          decoration: InputDecoration(labelText: t.password),
        ),
        if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: LiveError(_error!)),
        const SizedBox(height: 16),
        FilledButton(key: const Key('login-submit'), onPressed: _busy ? null : _submit, child: Text(t.signIn)),
        TextButton(
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => RegisterScreen(controller: widget.controller))),
          child: Text(t.createAccount),
        ),
        TextButton(
          key: const Key('forgot-password'),
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => ForgotPasswordScreen(controller: widget.controller))),
          child: Text(t.forgotPassword),
        ),
      ]),
      ),
    );
  }
}

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> with ClearSecretsOnLeave {
  final _email = TextEditingController();
  final _password = TextEditingController();
  final _userId = TextEditingController();
  final _code = TextEditingController();
  bool _accepted = false;
  bool _registered = false;
  bool _busy = false;
  String? _error;

  @override
  List<TextEditingController> get secretControllers => [_password];

  @override
  void dispose() {
    discardAutofillIfOpen();
    clearSecrets();
    _email.dispose();
    _password.dispose();
    _userId.dispose();
    _code.dispose();
    super.dispose();
  }

  Future<void> _register() async {
    final t = AppLocalizations.of(context)!;
    if (!_accepted) {
      setState(() => _error = t.consentRequired);
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.controller.repository
          .register(email: _email.text.trim(), password: _password.text, policyVersion: policyVersion);
      finishAutofill(save: true);
      if (mounted) {
        clearSecrets();
        setState(() => _registered = true);
      }
    } on ApiException catch (e) {
      finishAutofill(save: false);
      if (mounted) setState(() => _error = e.failure == ApiFailure.validation ? _validationText(t, e) : errorText(t, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  String _validationText(AppLocalizations t, ApiException e) {
    if (e.fields.contains('password')) return t.passwordHelp;
    if (e.fields.contains('email')) return t.emailInvalid;
    if (e.fields.contains('acceptterms')) return t.consentRequired;
    return t.genericError;
  }

  Future<void> _confirm() async {
    final t = AppLocalizations.of(context)!;
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await widget.controller.repository.confirmEmail(userId: _userId.text.trim(), code: _code.text.trim());
      if (!mounted) return;
      showNote(ScaffoldMessenger.of(context), t.confirmedMessage);
      Navigator.of(context).pop();
    } on ApiException {
      if (mounted) setState(() => _error = t.confirmFailed);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.createAccount)),
      body: AutofillGroup(
        child: ListView(padding: const EdgeInsets.all(24), children: [
        if (!_registered) ...[
          TextField(key: const Key('reg-email'), controller: _email, keyboardType: TextInputType.emailAddress, autofillHints: const [AutofillHints.email], decoration: InputDecoration(labelText: t.email)),
          TextField(key: const Key('reg-password'), controller: _password, obscureText: true, autofillHints: const [AutofillHints.newPassword], decoration: InputDecoration(labelText: t.password, helperText: t.passwordHelp, helperMaxLines: 2)),
          CheckboxListTile(
            key: const Key('reg-terms'),
            value: _accepted,
            onChanged: (v) => setState(() => _accepted = v ?? false),
            title: Text(t.acceptTerms),
            controlAffinity: ListTileControlAffinity.leading,
            contentPadding: EdgeInsets.zero,
          ),
          if (_error != null) LiveError(_error!),
          const SizedBox(height: 12),
          FilledButton(key: const Key('reg-submit'), onPressed: _busy ? null : _register, child: Text(t.createAccount)),
        ] else ...[
          Text(t.registerDone),
          TextField(key: const Key('confirm-userid'), controller: _userId, decoration: InputDecoration(labelText: t.accountId)),
          TextField(key: const Key('confirm-code'), controller: _code, decoration: InputDecoration(labelText: t.confirmCode)),
          if (_error != null) LiveError(_error!),
          const SizedBox(height: 12),
          FilledButton(key: const Key('confirm-submit'), onPressed: _busy ? null : _confirm, child: Text(t.confirm)),
        ],
      ]),
      ),
    );
  }
}

/// Two steps: request a code by email, then set a new password with it (F01-R2).
class ForgotPasswordScreen extends StatefulWidget {
  const ForgotPasswordScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<ForgotPasswordScreen> createState() => _ForgotPasswordScreenState();
}

class _ForgotPasswordScreenState extends State<ForgotPasswordScreen> with ClearSecretsOnLeave {
  final _email = TextEditingController();
  final _code = TextEditingController();
  final _password = TextEditingController();
  bool _sent = false;
  bool _busy = false;
  String? _error;

  @override
  List<TextEditingController> get secretControllers => [_password];

  @override
  void dispose() {
    discardAutofillIfOpen();
    clearSecrets();
    _email.dispose();
    _code.dispose();
    _password.dispose();
    super.dispose();
  }

  Future<void> _run(Future<void> Function() action, AppLocalizations t, {String? failText}) async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      await action();
    } on ApiException catch (e) {
      finishAutofill(save: false);
      if (mounted) setState(() => _error = failText ?? errorText(t, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    final repo = widget.controller.repository;
    return Scaffold(
      appBar: AppBar(title: Text(t.forgotPassword)),
      body: AutofillGroup(
        child: ListView(padding: const EdgeInsets.all(24), children: [
        if (!_sent) ...[
          Text(t.forgotPasswordHelp),
          TextField(key: const Key('forgot-email'), controller: _email, keyboardType: TextInputType.emailAddress, decoration: InputDecoration(labelText: t.email)),
          if (_error != null) LiveError(_error!),
          const SizedBox(height: 12),
          FilledButton(
            key: const Key('forgot-submit'),
            onPressed: _busy ? null : () => _run(() async {
                  await repo.forgotPassword(_email.text.trim());
                  if (mounted) setState(() => _sent = true);
                }, t),
            child: Text(t.sendResetCode),
          ),
        ] else ...[
          Text(t.resetSent),
          TextField(key: const Key('reset-code'), controller: _code, decoration: InputDecoration(labelText: t.resetCode)),
          TextField(key: const Key('reset-password'), controller: _password, obscureText: true, autofillHints: const [AutofillHints.newPassword], decoration: InputDecoration(labelText: t.newPassword, helperText: t.passwordHelp, helperMaxLines: 2)),
          if (_error != null) LiveError(_error!),
          const SizedBox(height: 12),
          FilledButton(
            key: const Key('reset-submit'),
            onPressed: _busy ? null : () => _run(() async {
                  await repo.resetPassword(email: _email.text.trim(), code: _code.text.trim(), newPassword: _password.text);
                  finishAutofill(save: true);
                  if (!context.mounted) return;
                  clearSecrets();
                  showNote(ScaffoldMessenger.of(context), t.passwordResetDone);
                  Navigator.of(context).pop();
                }, t, failText: t.resetFailed),
            child: Text(t.resetPassword),
          ),
        ],
      ]),
      ),
    );
  }
}
