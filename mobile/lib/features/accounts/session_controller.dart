import 'package:flutter/foundation.dart';

import 'accounts_repository.dart';
import 'models.dart';

enum SessionMode { loading, signedOut, parent, child }

/// App-level state for F01: who is signed in and whether the device is in parent or child mode.
class SessionController extends ChangeNotifier {
  SessionController(this.repository);

  final AccountsRepository repository;

  SessionMode mode = SessionMode.loading;
  List<ChildProfile> profiles = const [];
  ChildProfile? active;

  Future<void> start() async {
    if (await repository.hasSession()) {
      try {
        profiles = await repository.listProfiles();
        mode = SessionMode.parent;
      } on ApiException {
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

  Future<void> signOut() async {
    await repository.signOut();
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
    active = profile;
    mode = SessionMode.child;
    notifyListeners();
  }

  /// Leaving child mode requires the parent gate: the caller must have passed it.
  void exitChildMode() {
    active = null;
    mode = SessionMode.parent;
    notifyListeners();
  }

  Future<PinResult> verifyPin(String pin) => repository.verifyPin(pin);

  Future<void> setPin(String pin, {String? currentPin, String? currentPassword}) =>
      repository.setPin(pin, currentPin: currentPin, currentPassword: currentPassword);

  Future<void> deleteAccount(String password) async {
    await repository.requestAccountDeletion(password);
    await signOut();
  }
}
