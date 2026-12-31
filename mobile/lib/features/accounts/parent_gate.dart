import 'package:material_ui/material_ui.dart';

import '../../l10n/app_localizations.dart';
import 'models.dart';
import 'session_controller.dart';
import '../../core/ui/notes.dart';

/// Parent gate (F01-R5): asks for the parent PIN, or helps create one if none exists.
/// Returns true only if the PIN was verified (or newly created) by the server.
Future<bool> showParentGate(BuildContext context, SessionController controller, {bool allowCreate = true}) async {
  final result = await showDialog<bool>(
    context: context,
    barrierDismissible: false,
    builder: (_) => _PinDialog(controller: controller, allowCreate: allowCreate),
  );
  return result ?? false;
}

/// Gate for changing child profiles (add, edit incl. age band, delete; F01-R5, CHILD_PRIVACY section 3, decision D7).
/// Passes at once when the PIN was already verified in this run (`pinEnsured`), and when the family has no PIN yet (nothing to ask;
/// the PIN is still forced before child mode and Settings). If the status cannot be read, the gate asks (fail closed).
Future<bool> requireParentGate(BuildContext context, SessionController controller) async {
  if (controller.pinEnsured) return true;
  try {
    if (!(await controller.accountStatus()).pinSet) return true;
  } on ApiException {
    // Unknown: fall through to the gate.
  }
  if (!context.mounted) return false;
  return showParentGate(context, controller);
}

class _PinDialog extends StatefulWidget {
  const _PinDialog({required this.controller, required this.allowCreate});
  final SessionController controller;
  final bool allowCreate;

  @override
  State<_PinDialog> createState() => _PinDialogState();
}

class _PinDialogState extends State<_PinDialog> {
  final _pin = TextEditingController();
  bool _creating = false;
  bool _busy = false;
  String? _error;

  @override
  void dispose() {
    _pin.dispose();
    super.dispose();
  }

  bool get _valid => isValidPin(_pin.text);

  Future<void> _submit() async {
    final t = AppLocalizations.of(context)!;
    if (!_valid) {
      setState(() => _error = t.pinInvalid);
      return;
    }
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      if (_creating) {
        await widget.controller.setPin(_pin.text);
        if (mounted) Navigator.of(context).pop(true);
        return;
      }
      switch (await widget.controller.verifyPin(_pin.text)) {
        case PinResult.ok:
          if (mounted) Navigator.of(context).pop(true);
        case PinResult.wrong:
          setState(() => _error = t.pinWrong);
        case PinResult.locked:
          setState(() => _error = t.pinLocked);
        case PinResult.notSet:
          // In child mode a missing PIN must never let the child create one and leave.
          if (widget.allowCreate) {
            setState(() => _creating = true);
          } else {
            setState(() => _error = t.genericError);
          }
      }
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = errorText(t, e));
    } finally {
      if (mounted) {
        setState(() {
          _busy = false;
          _pin.clear();
        });
      }
    }
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return AlertDialog(
      title: Text(_creating ? t.createPin : t.parentGate),
      content: Column(mainAxisSize: MainAxisSize.min, children: [
        if (_creating) Padding(padding: const EdgeInsets.only(bottom: 8), child: Text(t.createPinHelp)),
        TextField(
          key: const Key('pin-field'),
          controller: _pin,
          autofocus: true,
          obscureText: true,
          keyboardType: TextInputType.number,
          maxLength: 4,
          decoration: InputDecoration(labelText: _creating ? t.pin : t.enterPin, errorText: _error),
          onSubmitted: (_) => _submit(),
        ),
      ]),
      actions: [
        TextButton(key: const Key('pin-cancel'), onPressed: () => Navigator.of(context).pop(false), child: Text(t.cancel)),
        FilledButton(key: const Key('pin-submit'), onPressed: _busy ? null : _submit, child: Text(t.confirm)),
      ],
    );
  }
}
