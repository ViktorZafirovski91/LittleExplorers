/// Parsed release (ADR-0004 payload, ADR-0007 catalog view).
class Release {
  const Release({required this.language, required this.version, required this.categories, required this.questions});

  factory Release.fromJson(Map<String, dynamic> json) => Release(
        language: json['language'] as String,
        version: json['version'] as int,
        categories: [for (final c in json['categories'] as List) Category.fromJson(c as Map<String, dynamic>)],
        questions: [for (final q in json['questions'] as List) Question.fromJson(q as Map<String, dynamic>)],
      );

  final String language;
  final int version;
  final List<Category> categories;
  final List<Question> questions;
}

/// Optional illustration of a question or category (ADR-0012). The bytes are fetched by [hash]; they are not in the release.
class ImageRef {
  const ImageRef({required this.id, required this.hash, required this.width, required this.height, required this.alt});
  final String id;

  /// Lower-case hex SHA-256 of the image bytes (inside the signed payload).
  final String hash;
  final int width;
  final int height;

  /// Description in the release language; empty means decorative.
  final String alt;

  static final _hash = RegExp(r'^[0-9a-f]{64}$');

  /// Null when absent or malformed, so a bad image never breaks the release (the text still shows).
  static ImageRef? tryParse(Object? json) {
    if (json is! Map<String, dynamic>) return null;
    final hash = json['hash'];
    if (hash is! String || !_hash.hasMatch(hash)) return null;
    final w = json['w'];
    final h = json['h'];
    return ImageRef(
      id: json['id'] is String ? json['id'] as String : '',
      hash: hash,
      width: w is int && w > 0 ? w : 4,
      height: h is int && h > 0 ? h : 3,
      alt: json['alt'] is String ? json['alt'] as String : '',
    );
  }
}

class Category {
  const Category({required this.id, required this.name, this.image});
  factory Category.fromJson(Map<String, dynamic> json) =>
      Category(id: json['id'] as String, name: json['name'] as String, image: ImageRef.tryParse(json['image']));
  final String id;
  final String name;
  final ImageRef? image;
}

/// The three explanation levels, in the order of [ageBands] ('5-7', '8-10', '11-12').
class Levels {
  const Levels({required this.age5to7, required this.age8to10, required this.age11to12});
  final String age5to7;
  final String age8to10;
  final String age11to12;

  /// Text for an age band (F04-R2); an unknown band falls back to the middle level.
  String forBand(String band) => switch (band) {
        '5-7' => age5to7,
        '11-12' => age11to12,
        _ => age8to10,
      };
}

/// One cumulative layer (ADR-0011): text written in the vocabulary of [band] that adds to the layers below it.
class Layer {
  const Layer({required this.band, required this.text});
  final String band;
  final String text;
}

/// How many layers a child of [band] sees (ADR-0011): 5-7 one, 8-10 two, 11-12 three; an unknown band counts as 8-10.
int layerCountForBand(String band) => switch (band) {
      '5-7' => 1,
      '11-12' => 3,
      _ => 2,
    };

class Source {
  const Source({required this.citation, this.url});
  final String citation;
  final String? url;
}

/// One quiz item (F02-R9): multiple choice (2-4 options) or true/false (2 options). Feedback is computed on the device.
class QuizItem {
  const QuizItem({required this.kind, required this.prompt, required this.options, required this.correctIndex, this.layer = 1});
  final String kind;
  final String prompt;
  final List<String> options;
  final int correctIndex;

  /// Lowest layer (1..3) a child must have reached for this item to be shown (ADR-0011); missing or invalid means 1.
  final int layer;

  /// Null when the item is malformed (so one bad item never breaks the whole release).
  static QuizItem? tryParse(Object? json) {
    if (json is! Map<String, dynamic>) return null;
    final options = json['options'];
    final index = json['correctIndex'];
    final prompt = json['prompt'];
    if (options is! List || options.length < 2 || options.any((o) => o is! String) || index is! int || prompt is! String) return null;
    if (index < 0 || index >= options.length) return null;
    final layer = json['layer'];
    return QuizItem(
      kind: json['kind'] as String? ?? 'multiple_choice',
      prompt: prompt,
      options: options.cast<String>(),
      correctIndex: index,
      layer: layer is int && layer >= 1 && layer <= 3 ? layer : 1,
    );
  }
}

/// The server accepts at most 50 items per `quiz_completed` (`total <= 50`).
const maxQuizItems = 50;

class Question {
  const Question({
    required this.id,
    required this.categoryId,
    required this.tags,
    required this.ageBands,
    required this.isFree,
    required this.title,
    this.shortAnswer,
    this.levels,
    this.layers = const [],
    this.learningObjective,
    this.sources = const [],
    this.quiz = const [],
    this.image,
  });

  factory Question.fromJson(Map<String, dynamic> json) {
    final levels = json['levels'] as Map<String, dynamic>?;
    final parsedLevels = levels == null
        ? null
        : Levels(
            age5to7: levels['age5to7'] as String? ?? '',
            age8to10: levels['age8to10'] as String? ?? '',
            age11to12: levels['age11to12'] as String? ?? '',
          );
    final rawLayers = json['layers'];
    final layers = <Layer>[
      if (rawLayers is List)
        for (final l in rawLayers)
          if (l is Map<String, dynamic> && l['text'] is String) Layer(band: l['band'] as String? ?? '', text: l['text'] as String),
    ];
    return Question(
      id: json['id'] as String,
      categoryId: json['categoryId'] as String,
      tags: [for (final t in (json['tags'] as List? ?? const [])) t as String],
      ageBands: [for (final b in (json['ageBands'] as List? ?? const [])) b as String],
      // Fail-safe like the server: anything but an explicit true counts as locked.
      isFree: json['isFree'] == true,
      title: json['title'] as String,
      shortAnswer: json['shortAnswer'] as String?,
      levels: parsedLevels,
      // Older releases carry only `levels`: the same three strings are layers 1..3.
      layers: layers.isNotEmpty || parsedLevels == null
          ? layers
          : [
              Layer(band: '5-7', text: parsedLevels.age5to7),
              Layer(band: '8-10', text: parsedLevels.age8to10),
              Layer(band: '11-12', text: parsedLevels.age11to12),
            ],
      learningObjective: json['learningObjective'] as String?,
      sources: [
        for (final s in (json['sources'] as List? ?? const []))
          Source(citation: (s as Map<String, dynamic>)['citation'] as String, url: s['url'] as String?),
      ],
      quiz: [
        for (final item in (json['quiz'] as List? ?? const []))
          ?QuizItem.tryParse(item),
      ].take(maxQuizItems).toList(),
      image: ImageRef.tryParse(json['image']),
    );
  }

  final String id;
  final String categoryId;
  final List<String> tags;
  final List<String> ageBands;
  final bool isFree;
  final String title;
  final String? shortAnswer;
  final Levels? levels;

  /// Cumulative layers, simplest first (ADR-0011). Empty when the text is locked.
  final List<Layer> layers;
  final String? learningObjective;
  final List<Source> sources;

  /// Empty for locked questions and for questions without a quiz (the quiz step is then skipped).
  final List<QuizItem> quiz;

  /// Optional illustration; online only, never requested for a locked premium question.
  final ImageRef? image;

  /// True when this device holds the text. A premium question in the public catalog has a title only (F04-R9).
  bool get hasText => levels != null || layers.isNotEmpty;
}
