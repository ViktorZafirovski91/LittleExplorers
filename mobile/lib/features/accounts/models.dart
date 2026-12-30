/// Values mirrored from the backend contract (docs/…/ADR-0003). Move to a generated OpenAPI client when available.
const avatars = ['fox', 'owl', 'bear', 'cat', 'dog', 'panda', 'lion', 'frog'];
const ageBands = ['5-7', '8-10', '11-12'];
const supportedLanguages = ['mk', 'en'];

class ChildProfile {
  const ChildProfile({
    required this.id,
    required this.displayName,
    required this.avatar,
    required this.ageBand,
    required this.appLanguage,
    required this.learningLanguage,
  });

  factory ChildProfile.fromJson(Map<String, dynamic> json) => ChildProfile(
        id: json['id'] as String,
        displayName: json['displayName'] as String,
        avatar: json['avatar'] as String,
        ageBand: json['ageBand'] as String,
        appLanguage: json['appLanguage'] as String,
        learningLanguage: json['learningLanguage'] as String,
      );

  final String id;
  final String displayName;
  final String avatar;
  final String ageBand;
  final String appLanguage;
  final String learningLanguage;
}

/// Editable profile fields. Only what F01-R4 allows: no real name, birth date, photo or location.
class ProfileDraft {
  const ProfileDraft({
    required this.displayName,
    required this.avatar,
    required this.ageBand,
    required this.appLanguage,
    required this.learningLanguage,
  });

  final String displayName;
  final String avatar;
  final String ageBand;
  final String appLanguage;
  final String learningLanguage;

  Map<String, dynamic> toJson() => {
        'displayName': displayName,
        'avatar': avatar,
        'ageBand': ageBand,
        'appLanguage': appLanguage,
        'learningLanguage': learningLanguage,
      };
}

/// Non-sensitive account state from `GET /account/status`; clients use it to decide what to offer.
class AccountStatus {
  const AccountStatus({required this.deletionPending, this.deletionScheduledFor, this.pinSet = true});
  factory AccountStatus.fromJson(Map<String, dynamic> j) => AccountStatus(
        deletionPending: j['deletionPending'] == true,
        pinSet: j['pinSet'] != false, // unknown counts as set: the gate then asks
        deletionScheduledFor: j['deletionScheduledFor'] is String ? DateTime.tryParse(j['deletionScheduledFor'] as String)?.toLocal() : null,
      );
  final bool deletionPending;
  final DateTime? deletionScheduledFor;

  /// Whether the family has a parent PIN. False only when the server says so.
  final bool pinSet;
}

enum PinResult { ok, wrong, locked, notSet }

enum ApiFailure { validation, limitReached, unauthorized, forbidden, rateLimited, network, unknown }

class ApiException implements Exception {
  const ApiException(this.failure, {this.fields = const {}});
  final ApiFailure failure;

  /// Names of fields the server rejected (from its validation `errors` map), e.g. {'password'}.
  final Set<String> fields;
  @override
  String toString() => 'ApiException($failure)';
}

/// Same rule as the server: exactly four digits.
bool isValidPin(String pin) => RegExp(r'^\d{4}$').hasMatch(pin);
