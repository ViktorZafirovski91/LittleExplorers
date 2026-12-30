import 'dart:convert';
import 'dart:io';

import 'package:http/http.dart' as http;

import '../../core/api_client.dart';
import '../../core/token_store.dart';
import 'models.dart';

abstract class AccountsRepository {
  Future<bool> hasSession();
  Future<void> register({required String email, required String password, required String policyVersion});
  Future<void> confirmEmail({required String userId, required String code});
  Future<void> signIn({required String email, required String password});
  Future<void> signOut();
  Future<List<ChildProfile>> listProfiles();
  Future<ChildProfile> createProfile(ProfileDraft draft);
  Future<ChildProfile> updateProfile(String id, ProfileDraft draft);
  Future<void> deleteProfile(String id);
  Future<PinResult> verifyPin(String pin);
  Future<void> setPin(String pin, {String? currentPin, String? currentPassword});
  Future<void> requestAccountDeletion(String password);
  Future<void> cancelAccountDeletion();

  /// Whether a deletion is pending (and when it will happen). Throws [ApiException] when it cannot be read.
  Future<AccountStatus> accountStatus();

  /// The family's data as readable, pretty-printed JSON (F01-R6).
  Future<String> exportFamilyData();
  Future<void> forgotPassword(String email);
  Future<void> resetPassword({required String email, required String code, required String newPassword});
}

class ApiAccountsRepository implements AccountsRepository {
  ApiAccountsRepository(this._api, this._tokens);
  final ApiClient _api;
  final TokenStore _tokens;

  @override
  Future<bool> hasSession() async => await _tokens.read() != null;

  Future<ApiResponse> _call(Future<ApiResponse> Function() request) async {
    try {
      return await request();
    } on SocketException {
      throw const ApiException(ApiFailure.network);
    } on http.ClientException {
      throw const ApiException(ApiFailure.network);
    }
  }

  ApiException _fail(ApiResponse r) {
    final errors = r.body is Map ? (r.body as Map)['errors'] : null;
    final fields = errors is Map ? errors.keys.map((k) => k.toString().toLowerCase()).toSet() : <String>{};
    return switch (r.status) {
      400 => ApiException(ApiFailure.validation, fields: fields),
      401 => const ApiException(ApiFailure.unauthorized),
      403 => const ApiException(ApiFailure.forbidden),
      409 => const ApiException(ApiFailure.limitReached),
      429 => const ApiException(ApiFailure.rateLimited),
      _ => const ApiException(ApiFailure.unknown),
    };
  }

  @override
  Future<void> register({required String email, required String password, required String policyVersion}) async {
    final r = await _call(() => _api.post('/auth/register',
        {'email': email, 'password': password, 'acceptTerms': true, 'policyVersion': policyVersion}));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<void> confirmEmail({required String userId, required String code}) async {
    final r = await _call(() => _api.post('/auth/confirm-email', {'userId': userId, 'code': code}));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<void> signIn({required String email, required String password}) async {
    final r = await _call(() => _api.post('/auth/login', {'email': email, 'password': password}));
    if (!r.ok) throw _fail(r);
    final body = r.body! as Map<String, dynamic>;
    await _tokens.write(Tokens(access: body['accessToken'] as String, refresh: body['refreshToken'] as String));
  }

  @override
  Future<void> signOut() async {
    try {
      await _api.post('/auth/logout'); // best effort: revokes refresh tokens on the server
    } on Exception {
      // offline sign-out still clears the local session below
    }
    await _tokens.clear();
  }

  @override
  Future<List<ChildProfile>> listProfiles() async {
    final r = await _call(() => _api.get('/profiles'));
    if (!r.ok) throw _fail(r);
    return (r.body! as List).map((e) => ChildProfile.fromJson(e as Map<String, dynamic>)).toList();
  }

  @override
  Future<ChildProfile> createProfile(ProfileDraft draft) async {
    final r = await _call(() => _api.post('/profiles', draft.toJson()));
    if (!r.ok) throw _fail(r);
    return ChildProfile.fromJson(r.body! as Map<String, dynamic>);
  }

  @override
  Future<ChildProfile> updateProfile(String id, ProfileDraft draft) async {
    final r = await _call(() => _api.put('/profiles/$id', draft.toJson()));
    if (!r.ok) throw _fail(r);
    return ChildProfile.fromJson(r.body! as Map<String, dynamic>);
  }

  @override
  Future<void> deleteProfile(String id) async {
    final r = await _call(() => _api.delete('/profiles/$id'));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<PinResult> verifyPin(String pin) async {
    final r = await _call(() => _api.post('/family/pin/verify', {'pin': pin}));
    return switch (r.status) {
      204 => PinResult.ok,
      403 => PinResult.wrong,
      429 => PinResult.locked,
      409 => PinResult.notSet,
      _ => throw _fail(r),
    };
  }

  @override
  Future<void> setPin(String pin, {String? currentPin, String? currentPassword}) async {
    final r = await _call(() => _api.put('/family/pin', {
          'pin': pin,
          'currentPin': ?currentPin,
          'currentPassword': ?currentPassword,
        }));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<void> requestAccountDeletion(String password) async {
    final r = await _call(() => _api.post('/family/delete', {'password': password}));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<void> cancelAccountDeletion() async {
    final r = await _call(() => _api.post('/family/delete/cancel'));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<AccountStatus> accountStatus() async {
    final r = await _call(() => _api.get('/account/status'));
    if (!r.ok) throw _fail(r);
    if (r.body is! Map<String, dynamic>) throw const ApiException(ApiFailure.unknown);
    return AccountStatus.fromJson(r.body! as Map<String, dynamic>);
  }

  @override
  Future<String> exportFamilyData() async {
    final r = await _call(() => _api.get('/family/export'));
    if (!r.ok) throw _fail(r);
    if (r.body == null) throw const ApiException(ApiFailure.unknown);
    return const JsonEncoder.withIndent('  ').convert(r.body);
  }

  @override
  Future<void> forgotPassword(String email) async {
    final r = await _call(() => _api.post('/auth/forgot-password', {'email': email}));
    if (!r.ok) throw _fail(r);
  }

  @override
  Future<void> resetPassword({required String email, required String code, required String newPassword}) async {
    final r = await _call(() => _api.post('/auth/reset-password', {'email': email, 'code': code, 'newPassword': newPassword}));
    if (!r.ok) throw _fail(r);
  }
}
