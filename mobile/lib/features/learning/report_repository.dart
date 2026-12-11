import 'dart:io';

import 'package:http/http.dart' as http;

import '../../core/api_client.dart';

/// The fixed reasons a child can pick (ADR-0005). The wire value is [code]; there is no free text.
enum ReportReason {
  wrongFact('wrong_fact'),
  unclear('unclear'),
  typoTranslation('typo_translation'),
  quizWrong('quiz_wrong'),
  inappropriate('inappropriate'),
  other('other');

  const ReportReason(this.code);
  final String code;
}

enum ReportOutcome { sent, notFound, rateLimited, failed }

/// Sends a reader error report (F02-R8). Faked in widget tests.
abstract class ReportRepository {
  /// Never throws; the outcome says what to tell the child. Nothing is queued or stored.
  Future<ReportOutcome> submit(String questionId, String locale, ReportReason reason);
}

class ApiReportRepository implements ReportRepository {
  ApiReportRepository(this._api);
  final ApiClient _api;

  @override
  Future<ReportOutcome> submit(String questionId, String locale, ReportReason reason) async {
    try {
      // Only the question, the language shown and the reason: no profile, device or user id.
      final r = await _api.post('/content/questions/$questionId/reports', {'reasonCode': reason.code, 'locale': locale});
      if (r.ok) return ReportOutcome.sent;
      return switch (r.status) {
        404 => ReportOutcome.notFound,
        429 => ReportOutcome.rateLimited,
        _ => ReportOutcome.failed,
      };
    } on SocketException {
      return ReportOutcome.failed;
    } on http.ClientException {
      return ReportOutcome.failed;
    }
  }
}
