import 'package:little_explorers/features/accounts/accounts_repository.dart';
import 'package:little_explorers/features/accounts/models.dart';

/// In-memory stand-in for the backend, mirroring its rules (limit, PIN lock, password).
class FakeAccountsRepository implements AccountsRepository {
  FakeAccountsRepository({this.profileLimit = 2, this.pin, this.signedIn = false});

  int profileLimit;
  String? pin;
  bool signedIn;
  int wrongPinCount = 0;
  final List<ChildProfile> profiles = [];
  final registered = <String>[];
  bool deleted = false;
  int cancelCount = 0;
  int exportCount = 0;
  ApiException? exportError;
  ApiException? cancelError;
  final resetCodes = <String>[];
  int _next = 1;

  @override
  Future<bool> hasSession() async => signedIn;

  @override
  Future<void> register({required String email, required String password, required String policyVersion}) async {
    if (password.length < 10) throw const ApiException(ApiFailure.validation, fields: {'password'});
    registered.add('$email|$policyVersion');
  }

  @override
  Future<void> confirmEmail({required String userId, required String code}) async {
    if (code != 'good') throw const ApiException(ApiFailure.validation);
  }

  @override
  Future<void> signIn({required String email, required String password}) async {
    if (password != 'Correct-Horse-9') throw const ApiException(ApiFailure.unauthorized);
    signedIn = true;
  }

  @override
  Future<void> signOut() async => signedIn = false;

  @override
  Future<List<ChildProfile>> listProfiles() async => List.of(profiles);

  ChildProfile _make(String id, ProfileDraft d) => ChildProfile(
      id: id, displayName: d.displayName, avatar: d.avatar, ageBand: d.ageBand, appLanguage: d.appLanguage, learningLanguage: d.learningLanguage);

  @override
  Future<ChildProfile> createProfile(ProfileDraft draft) async {
    if (profiles.length >= profileLimit) throw const ApiException(ApiFailure.limitReached);
    final p = _make('p${_next++}', draft);
    profiles.add(p);
    return p;
  }

  @override
  Future<ChildProfile> updateProfile(String id, ProfileDraft draft) async {
    final i = profiles.indexWhere((p) => p.id == id);
    profiles[i] = _make(id, draft);
    return profiles[i];
  }

  @override
  Future<void> deleteProfile(String id) async => profiles.removeWhere((p) => p.id == id);

  @override
  Future<PinResult> verifyPin(String candidate) async {
    if (pin == null) return PinResult.notSet;
    if (wrongPinCount >= 5) return PinResult.locked;
    if (candidate == pin) return PinResult.ok;
    wrongPinCount++;
    return PinResult.wrong;
  }

  @override
  Future<void> setPin(String newPin, {String? currentPin, String? currentPassword}) async {
    if (pin != null && currentPin != pin && currentPassword == null) throw const ApiException(ApiFailure.forbidden);
    pin = newPin;
  }

  @override
  Future<void> requestAccountDeletion(String password) async {
    if (password != 'Correct-Horse-9') throw const ApiException(ApiFailure.forbidden);
    deleted = true;
  }

  @override
  Future<void> cancelAccountDeletion() async {
    if (cancelError != null) throw cancelError!;
    cancelCount++;
    deleted = false;
  }

  ApiException? statusError;
  int statusCount = 0;
  DateTime? deletionScheduledFor;

  @override
  Future<AccountStatus> accountStatus() async {
    statusCount++;
    if (statusError != null) throw statusError!;
    return AccountStatus(pinSet: pin != null, deletionPending: deleted, deletionScheduledFor: deleted ? (deletionScheduledFor ?? DateTime.utc(2027, 2, 14)) : null);
  }

  @override
  Future<String> exportFamilyData() async {
    if (exportError != null) throw exportError!;
    exportCount++;
    return '{\n  "account": {\n    "email": "parent@example.test"\n  },\n  "profiles": [${profiles.map((p) => '"${p.displayName}"').join(', ')}]\n}';
  }

  @override
  Future<void> forgotPassword(String email) async => resetCodes.add('good-reset');

  @override
  Future<void> resetPassword({required String email, required String code, required String newPassword}) async {
    if (code != 'good-reset' || newPassword.length < 10) throw const ApiException(ApiFailure.validation, fields: {'password'});
  }
}
