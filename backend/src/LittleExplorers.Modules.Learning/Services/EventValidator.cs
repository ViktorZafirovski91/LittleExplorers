using LittleExplorers.Modules.Learning.Domain;
using LittleExplorers.Modules.Learning.Endpoints;

namespace LittleExplorers.Modules.Learning.Services;

/// <summary>An event that passed the closed schema, with its timestamp already clamped.</summary>
internal sealed record ValidEvent(
    Guid Id, string Type, Guid QuestionId, string Language, DateTime OccurredAt,
    Guid? FromQuestionId, int? Correct, int? Total, bool? MeaningfullyViewed);

/// <summary>
/// The privacy contract of F04-R10 as code. Per event type exactly these fields are allowed; any other field makes the
/// whole batch invalid (400). Nothing here accepts or stores free text.
/// </summary>
internal static class EventValidator
{
    public const int MaxBatch = 50;
    public const int MaxQuizItems = 50;
    /// <summary>A client queue (F07) may upload late; older timestamps are clamped so one bad clock cannot rewrite history.</summary>
    public const int MaxEventAgeDays = 90;

    public static (List<ValidEvent>? Events, Dictionary<string, string[]>? Errors) Validate(
        EventDto[]? events, DateTime receivedAtUtc)
    {
        if (events is null || events.Length == 0) return (null, Error("events", "Send between 1 and 50 events."));
        if (events.Length > MaxBatch) return (null, Error("events", "Send at most 50 events per request."));

        var errors = new Dictionary<string, string[]>();
        var valid = new List<ValidEvent>(events.Length);
        for (var i = 0; i < events.Length; i++)
        {
            var problem = Check(events[i], receivedAtUtc, out var ok);
            if (problem is not null) errors[$"events[{i}]"] = [problem];
            else valid.Add(ok!);
        }
        return errors.Count > 0 ? (null, errors) : (valid, null);
    }

    private static Dictionary<string, string[]> Error(string field, string message) => new() { [field] = [message] };

    private static string? Check(EventDto? e, DateTime receivedAtUtc, out ValidEvent? ok)
    {
        ok = null;
        if (e is null) return "Event is missing.";
        if (e.Id is null || e.Id == Guid.Empty) return "id must be a GUID.";
        if (e.Type is null || !EventTypes.All.Contains(e.Type)) return "type is not one of the allowed event types.";
        if (e.QuestionId is null || e.QuestionId == Guid.Empty) return "questionId must be a GUID.";
        if (!IsLanguageCode(e.Language)) return "language must be a 2-3 letter lower-case code.";
        if (e.OccurredAt is null) return "occurredAt is required.";

        var opened = e.Type is EventTypes.QuestionOpened or EventTypes.RelatedQuestionOpened;
        var completed = e.Type == EventTypes.QuizCompleted;
        if (e.Type == EventTypes.RelatedQuestionOpened)
        {
            if (e.FromQuestionId is null || e.FromQuestionId == Guid.Empty) return "fromQuestionId is required for related_question_opened.";
        }
        else if (e.FromQuestionId is not null) return "fromQuestionId is not allowed for this event type.";
        if (!opened && e.MeaningfullyViewed is not null) return "meaningfullyViewed is not allowed for this event type.";
        if (completed)
        {
            if (e.Total is null || e.Correct is null) return "correct and total are required for quiz_completed.";
            if (e.Total < 1 || e.Total > MaxQuizItems) return "total must be between 1 and 50.";
            if (e.Correct < 0 || e.Correct > e.Total) return "correct must be between 0 and total.";
        }
        else if (e.Correct is not null || e.Total is not null) return "correct and total are only allowed for quiz_completed.";

        // Client clocks are not trusted: never later than receipt, never older than the allowed window.
        var occurred = e.OccurredAt.Value.UtcDateTime;
        var earliest = receivedAtUtc.AddDays(-MaxEventAgeDays);
        if (occurred > receivedAtUtc) occurred = receivedAtUtc;
        if (occurred < earliest) occurred = earliest;

        ok = new ValidEvent(
            e.Id.Value, e.Type, e.QuestionId.Value, e.Language!, occurred, e.FromQuestionId, e.Correct, e.Total,
            opened ? e.MeaningfullyViewed : null);
        return null;
    }

    internal static bool IsLanguageCode(string? s) =>
        s is { Length: >= 2 and <= 3 } && s.All(char.IsAsciiLetterLower);
}
