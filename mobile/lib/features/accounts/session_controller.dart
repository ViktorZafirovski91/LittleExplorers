import 'package:flutter/foundation.dart';

import '../../core/token_store.dart';
import 'accounts_repository.dart';
import 'models.dart';

enum SessionMode { loading, signedOut, parent, child }

/// App-level state for F01: who is signed in and whether the device is in parent or child mode.
class SessionController extends ChangeNotifier {
  SessionController(this.repository, {ModeStore? modeStore}) : _modeStore = modeStore ?? MemoryModeStore();

  final AccountsRepository repository;
  final ModeStore _modeStore;

  /// True once the parent PIN has been verified or created in this app run; entering child mode requires it.
  bool pinEnsured = false;

  SessionMode mode = SessionMode.loading;
  List<ChildProfile> profiles = const [];
  ChildProfile? active;

  Future<void> start() async {
    if (await repository.hasSession()) {
      try {
        profiles = await repository.listProfiles();
        final activeId = await _modeStore.readActiveProfile();
        final match = profiles.where((p) => p.id == activeId);
        // Child mode survives a restart: a restarted app must not hand the child the parent area.
        active = match.isEmpty ? null : match.first;
        mode = active == null ? SessionMode.parent : SessionMode.child;
        pinEnsured = active != null;
      } on ApiException {
        // Offline or expired: show sign-in; stored tokens are kept unless the server rejected them.
        mode = SessionMode.signedOut;
      }
    } else {
      mode = SessionMode.signedOut;
    }
    notifyListeners();
  }

  Future<void> signIn(String email, String password) async {
    await repository.signIn(email: email, password: password);
    profiles = await repository.listProfiles();
    mode = SessionMode.parent;
    notifyListeners();
  }

  /// Called by the API client when the session can no longer be refreshed.
  void handleUnauthorized() {
    profiles = const [];
    active = null;
    pinEnsured = false;
    mode = SessionMode.signedOut;
    _modeStore.writeActiveProfile(null);
    notifyListeners();
  }

  Future<void> signOut() async {
    await repository.signOut();
    await _modeStore.writeActiveProfile(null);
    pinEnsured = false;
    profiles = const [];
    active = null;
    mode = SessionMode.signedOut;
    notifyListeners();
  }

  Future<void> refreshProfiles() async {
    profiles = await repository.listProfiles();
    notifyListeners();
  }

  Future<void> saveProfile(ProfileDraft draft, {String? id}) async {
    if (id == null) {
      await repository.createProfile(draft);
    } else {
      await repository.updateProfile(id, draft);
    }
    await refreshProfiles();
  }

  Future<void> deleteProfile(String id) async {
    await repository.deleteProfile(id);
    await refreshProfiles();
  }

  /// Switching to a child profile needs no password (F01-R5).
  void enterChildMode(ChildProfile profile) {
    assert(pinEnsured, 'create or verify the parent PIN before entering child mode');
    active = profile;
    _modeStore.writeActiveProfile(profile.id);
    mode = SessionMode.child;
    notifyListeners();
  }

  /// Leaving child mode requires the parent gate: the caller must have passed it.
  void exitChildMode() {
    active = null;
    _modeStore.writeActiveProfile(null);
    mode = SessionMode.parent;
    notifyListeners();
  }

  Future<PinResult> verifyPin(String pin) async {
    final result = await repository.verifyPin(pin);
    if (result == PinResult.ok) pinEnsured = true;
    return result;
  }

  Future<void> setPin(String pin, {String? currentPin, String? currentPassword}) async {
    await repository.setPin(pin, currentPin: currentPin, currentPassword: currentPassword);
    pinEnsured = true;
  }

  Future<void> deleteAccount(String password) async {
    await repository.requestAccountDeletion(password);
    await signOut();
  }
}
