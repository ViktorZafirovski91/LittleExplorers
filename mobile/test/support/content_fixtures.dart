import 'dart:convert';
import 'dart:typed_data';

import 'package:crypto/crypto.dart';
import 'package:little_explorers/features/learning/content_repository.dart';
import 'package:little_explorers/features/learning/models.dart';
import 'package:little_explorers/features/learning/release_cache.dart';

/// A question as the server serialises it. Premium questions in the catalog keep the locked allow-list only.
Map<String, dynamic> questionJson(
  String id, {
  String category = 'c1',
  List<String> tags = const [],
  bool free = true,
  bool locked = false,
  String? title,
  String suffix = '',
  List<Map<String, dynamic>> quiz = const [],
  bool legacyLevelsOnly = false,
}) =>
    {
      'id': id,
      'categoryId': category,
      'tags': tags,
      'ageBands': ['5-7', '8-10', '11-12'],
      'isFree': free,
      'title': title ?? 'Title $id$suffix',
      if (!locked) ...{
        'shortAnswer': 'Short $id$suffix',
        if (!legacyLevelsOnly)
          'layers': [
            {'band': '5-7', 'text': 'Kid $id$suffix'},
            {'band': '8-10', 'text': 'Mid $id$suffix'},
            {'band': '11-12', 'text': 'Teen $id$suffix'},
          ],
        'levels': {'age5to7': 'Kid $id$suffix', 'age8to10': 'Mid $id$suffix', 'age11to12': 'Teen $id$suffix'},
        'learningObjective': 'Goal $id$suffix',
        'revision': 1,
        'sources': [
          {'citation': 'Source $id', 'url': null, 'dateChecked': '2026-01-01'}
        ],
        'quiz': quiz,
      },
    };

Map<String, dynamic> releaseJson(String language, int version, List<Map<String, dynamic>> questions,
        {List<Map<String, String>>? categories}) =>
    {
      'language': language,
      'version': version,
      'createdAt': '2026-12-01T00:00:00Z',
      'categories': categories ?? [{'id': 'c1', 'slug': 'space', 'name': 'Space $language'}],
      'questions': questions,
    };

Uint8List bytesOf(Map<String, dynamic> json) => Uint8List.fromList(utf8.encode(jsonEncode(json)));

String checksumOf(Uint8List bytes) => sha256.convert(bytes).toString();

Release releaseOf(String language, int version, List<Map<String, dynamic>> questions, {List<Map<String, String>>? categories}) =>
    Release.fromJson(releaseJson(language, version, questions, categories: categories));

/// Stand-in for the content repository in widget tests. A missing language fails with [failure].
class FakeContentRepository implements ContentRepository {
  FakeContentRepository({this.releases = const {}, this.failure = ContentFailure.offline});
  final Map<String, Release> releases;
  final ContentFailure failure;
  final loads = <String>[];
  /// The `signedIn` argument of every load (the portal must only ever ask for the public catalog).
  final signedInRequests = <bool>[];
  int clearCount = 0;

  @override
  Future<LoadedRelease> loadRelease(String language, {required bool signedIn, bool refresh = false}) async {
    loads.add('$language${refresh ? ' refresh' : ''}');
    signedInRequests.add(signedIn);
    final release = releases[language];
    if (release == null) throw ContentException(failure);
    return LoadedRelease(release, ReleaseTier.catalog);
  }

  @override
  Future<void> clearEntitled() async => clearCount++;
}

/// A quiz item as the release serialises it.
Map<String, dynamic> quizItemJson(String prompt, List<String> options, int correctIndex, {String kind = 'multiple_choice', int? layer}) =>
    {'kind': kind, 'prompt': prompt, 'options': options, 'correctIndex': correctIndex, 'layer': ?layer};

/// Three items: two multiple choice (correct = first option) and one true/false (correct = true).
List<Map<String, dynamic>> threeItemQuiz() => [
      quizItemJson('Which is a moon?', ['Luna', 'Mars', 'Venus'], 0),
      quizItemJson('How many moons does Earth have?', ['One', 'Two'], 0),
      quizItemJson('The Moon makes its own light.', ['True', 'False'], 1, kind: 'true_false'),
    ];
