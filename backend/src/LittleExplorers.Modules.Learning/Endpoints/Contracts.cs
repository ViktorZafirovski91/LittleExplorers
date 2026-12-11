using System.Text.Json.Serialization;

namespace LittleExplorers.Modules.Learning.Endpoints;

// Closed schema (F04-R10, acceptance 6): unknown JSON members are rejected, so a client cannot send free text.
// Strings in an event are only Type (a fixed list) and Language (a 2-3 letter code); everything else is a GUID, a number,
// a flag or a timestamp. A schema test fails the build if this record gains another string.
[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EventDto(
    Guid? Id, string? Type, Guid? QuestionId, string? Language, DateTimeOffset? OccurredAt,
    Guid? FromQuestionId, int? Correct, int? Total, bool? MeaningfullyViewed);

[JsonUnmappedMemberHandling(JsonUnmappedMemberHandling.Disallow)]
public sealed record EventBatchRequest(EventDto[]? Events);

public sealed record EventBatchResponse(int Accepted, int Duplicates);

public sealed record FavoriteItem(Guid QuestionId, DateTime AddedAt);

public sealed record FavoritesResponse(FavoriteItem[] Items);

public sealed record QuizSummary(int Attempts, int Total, int BestCorrect, int LatestCorrect, DateTime? LatestQuizAt);

public sealed record QuestionProgressItem(
    Guid QuestionId, Guid? CategoryId, DateTime? FirstOpenedAt, DateTime? LastOpenedAt, int OpenCount,
    DateTime? MeaningfullyViewedAt, QuizSummary? Quiz);

public sealed record ProgressTotals(
    int QuestionsOpened, int QuestionsMeaningfullyViewed, int QuizzesCompleted, int QuizAttempts, int Favorites);

public sealed record ProgressResponse(ProgressTotals Totals, QuestionProgressItem[] Questions);
