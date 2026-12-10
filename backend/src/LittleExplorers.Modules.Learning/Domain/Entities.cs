namespace LittleExplorers.Modules.Learning.Domain;

/// <summary>The closed list of event types (F04-R10, ADR-0007 section 5). Adding a type is a brief change, not a code-only change.</summary>
public static class EventTypes
{
    public const string QuestionOpened = "question_opened";
    public const string RelatedQuestionOpened = "related_question_opened";
    public const string QuizStarted = "quiz_started";
    public const string QuizCompleted = "quiz_completed";
    public const string FavoriteAdded = "favorite_added";

    public static readonly IReadOnlyList<string> All =
        [QuestionOpened, RelatedQuestionOpened, QuizStarted, QuizCompleted, FavoriteAdded];
}

/// <summary>
/// One privacy-safe event. Only ids, the type, a language code, timestamps and small numbers: no free text, no name,
/// no location (acceptance 6). A schema test fails the build if a string column other than Type and Language appears.
/// </summary>
public sealed class ProgressEvent
{
    /// <summary>Client-generated GUID, the idempotency key (unique per profile).</summary>
    public Guid Id { get; set; }
    /// <summary>Pseudonymous profile id (the only link to a child; no family id is stored here).</summary>
    public Guid ProfileId { get; set; }
    public string Type { get; set; } = string.Empty;
    public Guid QuestionId { get; set; }
    public string Language { get; set; } = string.Empty;
    public DateTime OccurredAt { get; set; }
    public DateTime ReceivedAt { get; set; }
    public Guid? FromQuestionId { get; set; }
    public int? Correct { get; set; }
    public int? Total { get; set; }
    public bool? MeaningfullyViewed { get; set; }
}

/// <summary>Per profile and question aggregate, updated in the same transaction as the event insert.</summary>
public sealed class QuestionProgress
{
    public Guid ProfileId { get; set; }
    public Guid QuestionId { get; set; }
    /// <summary>Snapshot of the question's category. Null until a Content-backed lookup port exists (see ADR-0007 notes).</summary>
    public Guid? CategoryId { get; set; }
    public DateTime? FirstOpenedAt { get; set; }
    public DateTime? LastOpenedAt { get; set; }
    public int OpenCount { get; set; }
    public DateTime? MeaningfullyViewedAt { get; set; }
    public int? BestCorrect { get; set; }
    public int? LatestCorrect { get; set; }
    public DateTime? LatestQuizAt { get; set; }
    public int? QuizTotal { get; set; }
    public int QuizAttempts { get; set; }
    /// <summary>Optimistic concurrency token: two batches updating the same row cannot silently overwrite each other.</summary>
    public int Version { get; set; }
}

public sealed class Favorite
{
    public Guid ProfileId { get; set; }
    public Guid QuestionId { get; set; }
    public DateTime AddedAt { get; set; }
}
