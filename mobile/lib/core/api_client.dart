import 'dart:convert';
import 'dart:typed_data';

import 'package:http/http.dart' as http;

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

/// Thin JSON client for the backend: adds the bearer token and refreshes it once on a 401.
class ApiClient {
  ApiClient({required this.baseUrl, required this.tokens, http.Client? client, this.onUnauthorized})
      : _http = client ?? http.Client();

  final String baseUrl;
  final TokenStore tokens;
  final http.Client _http;

  /// Called when the session can no longer be refreshed, so the app can return to sign-in.
  void Function()? onUnauthorized;
  Future<bool>? _refreshing;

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
    final request = http.Request(method, Uri.parse('$baseUrl/api/v1$path'))
      ..headers['Content-Type'] = 'application/json'
      ..headers.addAll(extraHeaders);
    if (stored != null) request.headers['Authorization'] = 'Bearer ${stored.access}';
    if (body != null) request.body = jsonEncode(body);
    final response = await http.Response.fromStream(await _http.send(request));

    if (response.statusCode == 401 && retry && stored != null && !path.startsWith('/auth/')) {
      // Concurrent 401s share one refresh call.
      final refreshed = await (_refreshing ??= _refresh(stored).whenComplete(() => _refreshing = null));
      if (refreshed) {
        return _sendHttp(method, path, body: body, retry: false, auth: auth, extraHeaders: extraHeaders);
      }
      onUnauthorized?.call();
    }
    return response;
  }

  Future<bool> _refresh(Tokens stored) async {
    final response = await _http.post(
      Uri.parse('$baseUrl/api/v1/auth/refresh'),
      headers: {'Content-Type': 'application/json'},
      body: jsonEncode({'refreshToken': stored.refresh}),
    );
    if (response.statusCode == 400 || response.statusCode == 401) {
      await tokens.clear(); // the refresh token is no longer valid
      return false;
    }
    if (response.statusCode != 200) return false; // server trouble: keep the session and let the caller fail
    final json = jsonDecode(response.body) as Map<String, dynamic>;
    await tokens.write(Tokens(access: json['accessToken'] as String, refresh: json['refreshToken'] as String));
    return true;
  }

  Object? _tryDecode(String text) {
    try {
      return jsonDecode(text);
    } on FormatException {
      return null;
    }
  }
}
