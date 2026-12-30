import 'package:flutter/services.dart';
import 'package:material_ui/material_ui.dart';

import '../../core/file_download.dart';
import '../../l10n/app_localizations.dart';
import 'models.dart';
import 'session_controller.dart';
import 'ui_helpers.dart';

/// Data export (F01-R6). Shows the family's data as readable text the parent can copy.
/// Reached only through the parent gate (via Settings). The text is kept in memory only, never logged or stored.
class ExportScreen extends StatefulWidget {
  const ExportScreen({super.key, required this.controller});
  final SessionController controller;

  @override
  State<ExportScreen> createState() => _ExportScreenState();
}

class _ExportScreenState extends State<ExportScreen> {
  bool _busy = false;
  String? _data;
  Object? _error;

  Future<void> _prepare() async {
    setState(() {
      _busy = true;
      _error = null;
    });
    try {
      final data = await widget.controller.exportFamilyData();
      if (mounted) setState(() => _data = data);
    } on ApiException catch (e) {
      if (mounted) setState(() => _error = e);
    } finally {
      if (mounted) setState(() => _busy = false);
    }
  }

  Future<void> _copy() async {
    final t = AppLocalizations.of(context)!;
    final messenger = ScaffoldMessenger.of(context);
    await Clipboard.setData(ClipboardData(text: _data!));
    messenger.showSnackBar(SnackBar(content: Text(t.exportDataCopied)));
  }

  void _download() {
    final t = AppLocalizations.of(context)!;
    final ok = downloadTextFile('little-explorers-family-data.json', _data!);
    ScaffoldMessenger.of(context).showSnackBar(SnackBar(content: Text(ok ? t.exportDataDownloaded : t.genericError)));
  }

  @override
  Widget build(BuildContext context) {
    final t = AppLocalizations.of(context)!;
    return Scaffold(
      appBar: AppBar(title: Text(t.exportData)),
      body: ListView(padding: const EdgeInsets.all(24), children: [
        Text(t.exportDataHelp),
        const SizedBox(height: 16),
        if (_error != null) ...[
          LiveError(errorText(t, _error!), key: const Key('export-error')),
          const SizedBox(height: 8),
        ],
        if (_data == null)
          FilledButton(
            key: const Key('export-prepare'),
            onPressed: _busy ? null : _prepare,
            child: _busy
                ? const SizedBox(height: 20, width: 20, child: CircularProgressIndicator(strokeWidth: 2))
                : Text(_error == null ? t.exportDataPrepare : t.exportDataRetry),
          )
        else ...[
          if (canDownloadFiles) ...[
            FilledButton.icon(key: const Key('export-download'), onPressed: _download, icon: const Icon(Icons.download), label: Text(t.exportDataDownload)),
            const SizedBox(height: 8),
          ],
          FilledButton.icon(key: const Key('export-copy'), onPressed: _copy, icon: const Icon(Icons.copy), label: Text(t.exportDataCopy)),
          const SizedBox(height: 16),
          SelectableText(_data!, key: const Key('export-text'), style: const TextStyle(fontFamily: 'monospace')),
        ],
      ]),
    );
  }
}
