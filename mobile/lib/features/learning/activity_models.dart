/// Learning API shapes (docs/02_FUNCTIONALITY/F04_DISCOVERY_LEARNING/LEARNING_API.md). Ids are the language-neutral question GUIDs.
library;

class QuizScore {
  const QuizScore({required this.attempts, required this.total, required this.bestCorrect, required this.latestCorrect, this.latestQuizAt});
  factory QuizScore.fromJson(Map<String, dynamic> json) => QuizScore(
        attempts: json['attempts'] as int,
        total: json['total'] as int,
        bestCorrect: json['bestCorrect'] as int,
        latestCorrect: json['latestCorrect'] as int,
        latestQuizAt: json['latestQuizAt'] == null ? null : DateTime.parse(json['latestQuizAt'] as String),
      );
  final int attempts;
  final int total;
  final int bestCorrect;
  final int latestCorrect;

  /// When the newest quiz of this question was completed; null from an older server (F05 period counts).
  final DateTime? latestQuizAt;
}

class QuestionProgress {
  const QuestionProgress({required this.questionId, required this.openCount, this.meaningfullyViewedAt, this.lastOpenedAt, this.quiz});
  factory QuestionProgress.fromJson(Map<String, dynamic> json) => QuestionProgress(
        questionId: json['questionId'] as String,
        openCount: json['openCount'] as int? ?? 0,
        meaningfullyViewedAt: json['meaningfullyViewedAt'] == null ? null : DateTime.parse(json['meaningfullyViewedAt'] as String),
        lastOpenedAt: json['lastOpenedAt'] == null ? null : DateTime.parse(json['lastOpenedAt'] as String),
        quiz: json['quiz'] == null ? null : QuizScore.fromJson(json['quiz'] as Map<String, dynamic>),
      );
  final String questionId;
  final int openCount;
  final DateTime? meaningfullyViewedAt;

  /// Last time the question was opened; the parent dashboard's period filter uses it (F05).
  final DateTime? lastOpenedAt;
  final QuizScore? quiz;
  bool get meaningfullyViewed => meaningfullyViewedAt != null;
}

class ProgressTotals {
  const ProgressTotals({this.questionsOpened = 0, this.questionsMeaningfullyViewed = 0, this.quizzesCompleted = 0, this.quizAttempts = 0, this.favorites = 0});
  factory ProgressTotals.fromJson(Map<String, dynamic> json) => ProgressTotals(
        questionsOpened: json['questionsOpened'] as int? ?? 0,
        questionsMeaningfullyViewed: json['questionsMeaningfullyViewed'] as int? ?? 0,
        quizzesCompleted: json['quizzesCompleted'] as int? ?? 0,
        quizAttempts: json['quizAttempts'] as int? ?? 0,
        favorites: json['favorites'] as int? ?? 0,
      );
  final int questionsOpened;
  final int questionsMeaningfullyViewed;
  final int quizzesCompleted;
  final int quizAttempts;
  final int favorites;
}

class Progress {
  const Progress({this.totals = const ProgressTotals(), this.questions = const []});
  factory Progress.fromJson(Map<String, dynamic> json) => Progress(
        totals: ProgressTotals.fromJson(json['totals'] as Map<String, dynamic>? ?? const {}),
        questions: [for (final q in (json['questions'] as List? ?? const [])) QuestionProgress.fromJson(q as Map<String, dynamic>)],
      );
  final ProgressTotals totals;
  final List<QuestionProgress> questions;
}

/// Event types accepted by the closed-schema endpoint (F04-R10).
enum EventType {
  questionOpened('question_opened'),
  relatedQuestionOpened('related_question_opened'),
  quizStarted('quiz_started'),
  quizCompleted('quiz_completed'),
  favoriteAdded('favorite_added');

  const EventType(this.wire);
  final String wire;
}

/// An event waiting to be sent. Only ids, a type, the content language, a time and counts: never text, names or location.
/// The [id] is generated once and reused on every retry (the server de-duplicates on it).
class PendingEvent {
  const PendingEvent(this.profileId, this.json);
  factory PendingEvent.fromJson(Map<String, dynamic> json) =>
      PendingEvent(json['profileId'] as String, Map<String, dynamic>.from(json['event'] as Map));
  final String profileId;
  final Map<String, dynamic> json;
  String get id => json['id'] as String;
  Map<String, dynamic> toJson() => {'profileId': profileId, 'event': json};
}

/// What the server said about a batch.
enum SendResult {
  /// Stored (or already stored): remove from the queue.
  sent,

  /// Network, server or auth trouble: keep and retry later with the same ids.
  retryLater,

  /// The server will never accept it (400 invalid, 404 profile gone): drop it.
  rejected,
}
