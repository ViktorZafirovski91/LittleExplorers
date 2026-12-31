import 'dart:convert';
import 'dart:typed_data';

import 'package:http/http.dart' as http;

import 'refresh_lock.dart';
import 'token_store.dart';

class ApiResponse {
  const ApiResponse(this.status, this.body);
  final int status;
  final Object? body;
  bool get ok => status >= 200 && status < 300;
}

/// Undecoded response: the content cache needs the exact bytes (checksum) and the headers (ETag, signature).
class RawResponse {
  const RawResponse(this.status, this.bytes, this.headers);
  final int status;
  final Uint8List bytes;

  /// Header names are lower-case.
  final Map<String, String> headers;
}

enum _Refresh { done, rejected, failed }

/// Thin JSON client for the backend: adds the bearer token and refreshes it once on a 401.
class ApiClient {
  ApiClient({required this.baseUrl,
      required this.tokens,
      http.Client? client,
      this.onUnauthorized,
      RefreshLock? refreshLock,
      this.refreshTimeout = const Duration(seconds: 15)})
      : _http = client ?? http.Client(),
        refreshLock = refreshLock ?? createRefreshLock();

  final String baseUrl;
  final TokenStore tokens;
  final http.Client _http;

  /// Serialises refreshes across browser tabs (web); a no-op on phones.
  final RefreshLock refreshLock;
  final Duration refreshTimeout;

  /// Called when the session can no longer be refreshed, so the app can return to sign-in.
  void Function()? onUnauthorized;
  Future<_Refresh>? _refreshing;

  Future<ApiResponse> get(String path) => _send('GET', path);
  Future<ApiResponse> post(String path, [Object? body]) => _send('POST', path, body);
  Future<ApiResponse> put(String path, Object? body) => _send('PUT', path, body);
  Future<ApiResponse> delete(String path) => _send('DELETE', path);

  /// GET without decoding. [auth] false sends no bearer token (anonymous catalog); a 401 then never triggers a refresh.
  Future<RawResponse> getRaw(String path, {bool auth = true, Map<String, String> headers = const {}}) async {
    final response = await _sendHttp('GET', path, extraHeaders: headers, auth: auth);
    return RawResponse(response.statusCode, response.bodyBytes, response.headers);
  }

  Future<ApiResponse> _send(String method, String path, [Object? body]) async {
    final response = await _sendHttp(method, path, body: body);
    return ApiResponse(response.statusCode, response.body.isEmpty ? null : _tryDecode(response.body));
  }

  Future<http.Response> _sendHttp(String method, String path,
      {Object? body, bool retry = true, bool auth = true, Map<String, String> extraHeaders = const {}}) async {
    final stored = auth ? await tokens.read() : null;
    if (stored != null && stored.access.isEmpty && retry && !path.startsWith('/auth/')) {
      // After a web reload only the refresh token is left: refresh first instead of sending a request that must 401 (QA D12).
      switch (await _refreshShared(stored)) {
        case _Refresh.done:
          return _sendHttp(method, path, body: body, retry: false, auth: auth, extraHeaders: extraHeaders);
        case _Refresh.rejected:
          onUnauthorized?.call();
        case _Refresh.failed:
          break; // send it anyway: the caller sees the 401 and the session is kept
      }
    }
    final request = http.Request(method, Uri.parse('$baseUrl/api/v1$path'))
      ..headers['Content-Type'] = 'application/json'
      ..headers.addAll(extraHeaders);
    if (stored != null) request.headers['Authorization'] = 'Bearer ${stored.access}';
    if (body != null) request.body = jsonEncode(body);
    final response = await http.Response.fromStream(await _http.send(request));

    if (response.statusCode == 401 && retry && stored != null && !path.startsWith('/auth/')) {
      // Concurrent 401s share one refresh call (ADR-0010 S2: refresh tokens are single use).
      switch (await _refreshShared(stored)) {
        case _Refresh.done:
          return _sendHttp(method, path, body: body, retry: false, auth: auth, extraHeaders: extraHeaders);
        case _Refresh.rejected:
          onUnauthorized?.call();
        case _Refresh.failed:
          break; // network/server trouble: keep the session, the caller sees the 401
      }
    }
    return response;
  }

  Future<_Refresh> _refreshShared(Tokens used) {
    final running = _refreshing;
    if (running != null) return running;
    // The in-process future covers this tab; the lock covers other tabs of the same browser profile.
    final f = refreshLock.synchronized(() => _refresh(used));
    _refreshing = f;
    return f.whenComplete(() => _refreshing = null);
  }

  /// [used] is what the failed request was sent with. Never sends a refresh token that was already rotated.
  Future<_Refresh> _refresh(Tokens used) async {
    try {
      final current = await tokens.read(); // re-read: another refresh (or tab) may have finished meanwhile
      if (current == null) return _Refresh.rejected; // signed out in the meantime
      if (current.access != used.access || current.refresh != used.refresh) return _Refresh.done; // retry with the new access token
      final response = await _http
          .post(
            Uri.parse('$baseUrl/api/v1/auth/refresh'),
            headers: {'Content-Type': 'application/json'},
            body: jsonEncode({'refreshToken': current.refresh}),
          )
          .timeout(refreshTimeout);
      if (response.statusCode == 400 || response.statusCode == 401) {
        // The refresh token is no longer valid; do not wipe a newer pair another tab stored meanwhile.
        final latest = await tokens.read();
        if (latest == null || latest.refresh == current.refresh) {
          await tokens.clear();
          return _Refresh.rejected;
        }
        return _Refresh.done;
      }
      if (response.statusCode != 200) return _Refresh.failed;
      final json = jsonDecode(response.body) as Map<String, dynamic>;
      // Persist the rotated pair BEFORE the request is retried: the old refresh token is now dead on the server.
      await tokens.write(Tokens(access: json['accessToken'] as String, refresh: json['refreshToken'] as String));
      return _Refresh.done;
    } on Exception {
      // Timeout, socket error or bad body. Stored tokens stay. If the server did rotate but the response was lost,
      // the next refresh (>20 s later, beyond the grace window) is treated as reuse: the family is revoked, the server
      // answers 401, and the code above clears the tokens and calls onUnauthorized (sign-in). Unavoidable edge.
      return _Refresh.failed;
    }
  }

  Object? _tryDecode(String text) {
    try {
      return jsonDecode(text);
    } on FormatException {
      return null;
    }
  }
}
