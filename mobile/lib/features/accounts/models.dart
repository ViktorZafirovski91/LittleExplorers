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

enum PinResult { ok, wrong, locked, notSet }

enum ApiFailure { validation, limitReached, unauthorized, forbidden, network, unknown }

class ApiException implements Exception {
  const ApiException(this.failure, [this.detail]);
  final ApiFailure failure;
  final String? detail;
  @override
  String toString() => 'ApiException($failure)';
}
