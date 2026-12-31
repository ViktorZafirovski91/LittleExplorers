import 'package:flutter/foundation.dart';

import '../../core/bilingual_store.dart';
import '../../core/locale_store.dart';
import '../../core/token_store.dart';
import '../language/locale_resolution.dart';
import 'accounts_repository.dart';
import 'models.dart';

enum SessionMode { loading, chooseLanguage, signedOut, parent, child }

/// App-level state for F01: who is signed in and whether the device is in parent or child mode.
class SessionController extends ChangeNotifier {
  SessionController(this.repository, {ModeStore? modeStore, LocaleStore? localeStore, BilingualStore? bilingualStore, String? deviceLocale, this.skipLanguagePicker = false})
      : _modeStore = modeStore ?? MemoryModeStore(),
        _localeStore = localeStore ?? MemoryLocaleStore(),
        _bilingualStore = bilingualStore ?? MemoryBilingualStore(),
        deviceLanguage = matchSupportedLanguage(deviceLocale ?? PlatformDispatcher.instance.locale.toLanguageTag()) ?? 'en';

  final AccountsRepository repository;
  final ModeStore _modeStore;
  final LocaleStore _localeStore;
  final BilingualStore _bilingualStore;

  /// Web portal: no first-launch language picker; the browser language is the default and the sign-in screen has a switch.
  final bool skipLanguagePicker;

  /// Parent setting for the bilingual "Both" view on the question screen (F03-R4). On unless a parent turned it off.
  bool bilingualEnabled = true;

  Future<void> setBilingualEnabled(bool enabled) async {
    bilingualEnabled = enabled;
    notifyListeners();
    await _bilingualStore.write(enabled);
  }

  /// Supported language closest to the device locale (English if unsupported); pre-selects the first-launch picker.
  final String deviceLanguage;

  /// The language the user picked at first launch (F03-R1); null until then. Also the parent/portal language.
  String? appLanguageChoice;

  /// Language of the UI right now: the active child's app language, otherwise the language picked at first launch.
  String get uiLanguage => active?.appLanguage ?? appLanguageChoice ?? deviceLanguage;

  /// Language for learning content (F03-R3): profile learning language, profile app language, device, English.
  String get contentLanguage =>
      resolveLanguage(learning: active?.learningLanguage, app: active?.appLanguage, device: appLanguageChoice ?? deviceLanguage);

  Future<void> chooseLanguage(String code) async {
    appLanguageChoice = matchSupportedLanguage(code) ?? deviceLanguage;
    await _localeStore.write(appLanguageChoice!);
    await start();
  }

  /// Change the app language after first launch (F03-R1: "changeable later").
  Future<void> setAppLanguage(String code) async {
    appLanguageChoice = matchSupportedLanguage(code) ?? appLanguageChoice ?? deviceLanguage;
    await _localeStore.write(appLanguageChoice!);
    notifyListeners();
  }

  /// True once the parent PIN has been verified or created in this app run; entering child mode requires it.
  bool pinEnsured = false;

  SessionMode mode = SessionMode.loading;
  List<ChildProfile> profiles = const [];
  ChildProfile? active;

  Future<void> start() async {
    appLanguageChoice ??= matchSupportedLanguage(await _localeStore.read());
    bilingualEnabled = await _bilingualStore.read() ?? true;
    if (appLanguageChoice == null && !skipLanguagePicker) {
      mode = SessionMode.chooseLanguage;
      notifyListeners();
      return;
    }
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

  /// Told when a profile (a set of ids) or the whole account (null) was deleted on the server, so that data kept on the
  /// device for them (the unsent learning events) is dropped too (ADR-0003, F04-R10).
  void Function(Set<String>? profileIds)? onDataErased;

  Future<void> deleteProfile(String id) async {
    await repository.deleteProfile(id);
    onDataErased?.call({id});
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
    onDataErased?.call(null);
    await signOut();
  }

  /// Undo a pending deletion request (the server keeps the account for the 30-day grace period).
  Future<void> cancelAccountDeletion() => repository.cancelAccountDeletion();

  Future<AccountStatus> accountStatus() => repository.accountStatus();

  Future<String> exportFamilyData() => repository.exportFamilyData();
}
