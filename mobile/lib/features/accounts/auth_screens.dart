import 'package:flutter/material.dart';

import '../../l10n/app_localizations.dart';
import 'models.dart';
import 'session_controller.dart';
import 'ui_helpers.dart';

/// Version of the terms/privacy text the parent agrees to; stored with the consent record (F01-R7).
const policyVersion = '2026-12';

class LoginScreen extends StatefulWidget {
  const LoginScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<LoginScreen> createState() => _LoginScreenState();
}

class _LoginScreenState extends State<LoginScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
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
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.failure == ApiFailure.unauthorized ? t.signInFailed : errorText(t, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.appTitle)),
      body: ListView(padding: const EdgeInsets.all(24), children: [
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
          decoration: InputDecoration(labelText: t.password),
        ),
        if (_error != null) Padding(padding: const EdgeInsets.only(top: 12), child: Text(_error!, style: TextStyle(color: Theme.of(context).colorScheme.error))),
        const SizedBox(height: 16),
        FilledButton(key: const Key('login-submit'), onPressed: _busy ? null : _submit, child: Text(t.signIn)),
        TextButton(
          onPressed: () => Navigator.of(context).push(MaterialPageRoute<void>(builder: (_) => RegisterScreen(controller: widget.controller))),
          child: Text(t.createAccount),
        ),
      ]),
    );
  }
}

class RegisterScreen extends StatefulWidget {
  const RegisterScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<RegisterScreen> createState() => _RegisterScreenState();
}

class _RegisterScreenState extends State<RegisterScreen> {
  final _email = TextEditingController();
  final _password = TextEditingController();
  final _userId = TextEditingController();
  final _code = TextEditingController();
  bool _accepted = false;
  bool _registered = false;
  bool _busy = false;
  String? _error;
  String? _info;

  @override
  void dispose() {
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
      if (mounted) setState(() => _registered = true);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e.failure == ApiFailure.validation ? (e.detail ?? t.passwordHelp) : errorText(t, e));
    } finally {
      if (mounted) setState(() => _busy = false);
    }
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
      ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(t.confirmedMessage)));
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
    final errorStyle = TextStyle(color: Theme.of(context).colorScheme.error);
    return Scaffold(
      appBar: AppBar(title: Text(t.createAccount)),
      body: ListView(padding: const EdgeInsets.all(24), children: [
        if (!_registered) ...[
          TextField(key: const Key('reg-email'), controller: _email, keyboardType: TextInputType.emailAddress, decoration: InputDecoration(labelText: t.email)),
          TextField(key: const Key('reg-password'), controller: _password, obscureText: true, decoration: InputDecoration(labelText: t.password, helperText: t.passwordHelp, helperMaxLines: 2)),
          CheckboxListTile(
            key: const Key('reg-terms'),
            value: _accepted,
            onChanged: (v) => setState(() => _accepted = v ?? false),
            title: Text(t.acceptTerms),
            controlAffinity: ListTileControlAffinity.leading,
            contentPadding: EdgeInsets.zero,
          ),
          if (_error != null) Text(_error!, style: errorStyle),
          const SizedBox(height: 12),
          FilledButton(key: const Key('reg-submit'), onPressed: _busy ? null : _register, child: Text(t.createAccount)),
        ] else ...[
          Text(t.registerDone),
          TextField(key: const Key('confirm-userid'), controller: _userId, decoration: InputDecoration(labelText: t.accountId)),
          TextField(key: const Key('confirm-code'), controller: _code, decoration: InputDecoration(labelText: t.confirmCode)),
          if (_error != null) Text(_error!, style: errorStyle),
          if (_info != null) Text(_info!),
          const SizedBox(height: 12),
          FilledButton(key: const Key('confirm-submit'), onPressed: _busy ? null : _confirm, child: Text(t.confirm)),
        ],
      ]),
    );
  }
}
