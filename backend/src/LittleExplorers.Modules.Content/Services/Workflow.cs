using System.Text.Json;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Content.Services;

public sealed class ContentOptions
{
    public string SourceLanguage { get; set; } = "mk";
    public string[] Languages { get; set; } = ["mk", "en"];
    public ImageOptions Images { get; set; } = new();
}

/// <summary>Publish switches for question images (ADR-0012). Section <c>Content:Images</c>.</summary>
public sealed class ImageOptions
{
    /// <summary>
    /// Placeholder (and AI-assisted) art is never real content. False (default) blocks a release that contains such an image; true only in
    /// development and tests. Production must leave it false.
    /// </summary>
    public bool AllowPlaceholders { get; set; }

    /// <summary>Founder-controlled switch: when true, every question and category in a release needs an image. Default off.</summary>
    public bool RequireImage { get; set; }
}

public sealed record Actor(Guid Id, string Name, bool CanReview);

[System.Text.Json.Serialization.JsonUnmappedMemberHandling(System.Text.Json.Serialization.JsonUnmappedMemberHandling.Disallow)]
public sealed record QuizItem(string Kind, string Prompt, string[] Options, int CorrectIndex, int Layer = 1);

public sealed record TranslationInput(
    string Title, string ShortAnswer, string Level5To7, string Level8To10, string Level11To12,
    string LearningObjective, string Method, string? Engine, QuizItem[]? Quiz, string? ImageAlt = null, string? ImageCaption = null);

/// <summary><see cref="ChecksUnacknowledged"/> is a conflict (HTTP 409, code <c>checks_unacknowledged</c>): the check findings need an acknowledgement first (ADR-0006).</summary>
public enum Failure { None, NotFound, Invalid, Forbidden, Conflict, ChecksUnacknowledged }

public sealed record Outcome<T>(Failure Failure, string? Error, T? Value)
{
    public bool Ok => Failure == Failure.None;
}

public static class Outcome
{
    public static Outcome<T> Success<T>(T value) => new(Failure.None, null, value);
    public static Outcome<T> Fail<T>(Failure failure, string error) => new(failure, error, default);
}

/// <summary>
/// Enforces the review workflow of ADR-0002/0004: forward-only status, edits reset to draft,
/// author independence for approval, and an append-only revision history.
/// </summary>
public sealed class TranslationWorkflow(ContentDb db, IStaffDirectory staff, TranslationChecks checks, IOptions<ContentOptions> options, TimeProvider clock)
{
    /// <summary>History actions that change what a reviewer approves (text, sources, metadata).</summary>
    private static readonly string[] ContentChangeActions = ["created", "edited", "sources_changed", "metadata_changed"];

    internal const string ChecksUnacknowledgedMessage =
        "This translation has check findings that nobody has acknowledged yet. Review them and acknowledge them with a note first.";

    private static readonly string[] QuizKinds = ["multiple_choice", "true_false"];

    internal static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        // Keep Macedonian text readable (and ~3x smaller) instead of \\uXXXX escapes; safe for application/json.
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
    };

    internal static string? Validate(TranslationInput i, string locale, ContentOptions o)
    {
        if (!o.Languages.Contains(locale)) return $"Unsupported language '{locale}'.";
        if (string.IsNullOrWhiteSpace(i.Title) || i.Title.Length > 200) return "Title is required (max 200 characters).";
        if (string.IsNullOrWhiteSpace(i.ShortAnswer) || i.ShortAnswer.Length > 500) return "Short answer is required (max 500 characters).";
        foreach (var (name, text) in new[] { ("5-7", i.Level5To7), ("8-10", i.Level8To10), ("11-12", i.Level11To12) })
            if (string.IsNullOrWhiteSpace(text) || text.Length > 2000) return $"The {name} explanation is required (max 2000 characters).";
        if ((i.LearningObjective?.Length ?? 0) > 500) return "Learning objective is too long.";
        if (!TranslationMethods.All.Contains(i.Method)) return "Method must be original, machine or machine_edited.";
        if (locale == o.SourceLanguage && i.Method != TranslationMethods.Original) return "The source language text must have method 'original'.";
        if (locale != o.SourceLanguage && i.Method == TranslationMethods.Original) return "A translated text cannot have method 'original'.";
        if ((i.Engine?.Length ?? 0) > 64) return "Engine label is too long.";
        if ((i.ImageAlt?.Length ?? 0) > 200) return "Image alt text is too long (max 200 characters).";
        if ((i.ImageCaption?.Length ?? 0) > 300) return "Image caption is too long (max 300 characters).";
        foreach (var q in i.Quiz ?? [])
        {
            if (q is null) return "Quiz items must not be null.";
            if (!QuizKinds.Contains(q.Kind)) return "Quiz kind must be multiple_choice or true_false.";
            if (string.IsNullOrWhiteSpace(q.Prompt) || q.Prompt.Length > 300) return "Each quiz item needs a prompt (max 300 characters).";
            var optionCount = q.Options?.Length ?? 0;
            if (q.Kind == "true_false" ? optionCount != 2 : optionCount is < 2 or > 4) return "Quiz options: true_false needs 2, multiple_choice 2-4.";
            if (q.Options!.Any(string.IsNullOrWhiteSpace)) return "Quiz options must not be empty.";
            if (q.CorrectIndex < 0 || q.CorrectIndex >= optionCount) return "Quiz correct answer is out of range.";
            if (q.Layer is < 1 or > 3) return "Quiz layer must be 1, 2 or 3.";
        }
        return null;
    }

    private static string Snapshot(QuestionTranslation t) => JsonSerializer.Serialize(new
    {
        t.Locale, t.Title, t.ShortAnswer, t.Level5To7, t.Level8To10, t.Level11To12, t.LearningObjective,
        t.Method, t.Engine, Quiz = JsonSerializer.Deserialize<JsonElement>(t.QuizJson), t.ImageAlt, t.ImageCaption,
    }, Json);

    private void Record(QuestionTranslation t, string action, Actor actor) => db.TranslationRevisions.Add(new TranslationRevision
    {
        Id = Guid.NewGuid(), TranslationId = t.Id, Revision = t.Revision, Action = action,
        SnapshotJson = Snapshot(t), ActorId = actor.Id, ActorName = actor.Name, At = clock.GetUtcNow(),
    });

    private async Task<bool> TrySaveAsync(CancellationToken ct)
    {
        try
        {
            await db.SaveChangesAsync(ct);
            return true;
        }
        catch (DbUpdateConcurrencyException)
        {
            return false;
        }
        catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
        {
            // Two first saves of the same question + language raced: the loser hits the unique index.
            return false;
        }
    }

    /// <summary>
    /// Takes a question out of future releases. Archiving removes approved content from the library without a new
    /// review, so it is a Reviewer/Admin action and every translation gets a history entry (who and when).
    /// </summary>
    public async Task<Outcome<bool>> ArchiveAsync(Guid questionId, Actor actor, CancellationToken ct = default)
    {
        if (!actor.CanReview) return Outcome.Fail<bool>(Failure.Forbidden, "Only a Reviewer or Admin can archive a question.");
        var q = await db.Questions.FirstOrDefaultAsync(x => x.Id == questionId, ct);
        if (q is null) return Outcome.Fail<bool>(Failure.NotFound, "Question not found.");
        if (q.Archived) return Outcome.Success(true); // already archived: nothing to record again
        q.Archived = true; // archived, never deleted: progress records may refer to it
        foreach (var t in await db.QuestionTranslations.Where(x => x.QuestionId == questionId).ToListAsync(ct))
        {
            Record(t, "archived", actor); // status and revision stay as they were; only the history gains an entry
        }
        if (!await TrySaveAsync(ct)) return Outcome.Fail<bool>(Failure.Conflict, "The question was changed by someone else. Reload and try again.");
        return Outcome.Success(true);
    }

    /// <summary>
    /// Brings an archived question back. Content cannot be edited while archived, so each translation keeps the status
    /// and revision it had; the question simply re-enters future releases. Same rights as archiving; each translation
    /// gets a history entry (who and when).
    /// </summary>
    public async Task<Outcome<bool>> RestoreAsync(Guid questionId, Actor actor, CancellationToken ct = default)
    {
        if (!actor.CanReview) return Outcome.Fail<bool>(Failure.Forbidden, "Only a Reviewer or Admin can restore a question.");
        var q = await db.Questions.FirstOrDefaultAsync(x => x.Id == questionId, ct);
        if (q is null) return Outcome.Fail<bool>(Failure.NotFound, "Question not found.");
        if (!q.Archived) return Outcome.Success(true); // not archived: nothing to record
        q.Archived = false;
        foreach (var t in await db.QuestionTranslations.Where(x => x.QuestionId == questionId).ToListAsync(ct))
        {
            Record(t, "restored", actor);
        }
        if (!await TrySaveAsync(ct)) return Outcome.Fail<bool>(Failure.Conflict, "The question was changed by someone else. Reload and try again.");
        return Outcome.Success(true);
    }

    /// <summary>
    /// Sources and question metadata are part of what a reviewer approved, so changing them puts every
    /// translation of the question back into review (and records why in the history).
    /// </summary>
    public async Task ResetForChangeAsync(Guid questionId, string reason, Actor actor, CancellationToken ct = default)
    {
        var all = await db.QuestionTranslations.Where(t => t.QuestionId == questionId).ToListAsync(ct);
        var sourceLanguage = options.Value.SourceLanguage;
        var source = all.FirstOrDefault(t => t.Locale == sourceLanguage);
        var sourceBefore = source?.Revision;
        foreach (var t in all.Where(t => t.Status != TranslationStatus.MachineDraft))
        {
            t.Status = TranslationStatus.MachineDraft;
            t.CheckedById = null; t.CheckedAt = null; t.ApprovedById = null; t.ApprovedAt = null;
            t.Revision++;
            t.UpdatedAt = clock.GetUtcNow();
            Record(t, reason, actor);
        }
        // A sources/metadata change bumps the source's Revision but is not an edit of its text. A translation that
        // matched the source before the change still matches it, so it must not get a false source_changed warning.
        // One that was already behind (or saved before the source existed) keeps its genuine warning.
        if (source is not null && sourceBefore is { } before && source.Revision != before)
            foreach (var t in all.Where(t => t.Locale != sourceLanguage && t.SourceRevisionSeen == before))
                t.SourceRevisionSeen = source.Revision;
    }

    public async Task<Outcome<QuestionTranslation>> SaveAsync(Guid questionId, string locale, TranslationInput input, Actor actor, CancellationToken ct = default)
    {
        var question = await db.Questions.AsNoTracking().FirstOrDefaultAsync(q => q.Id == questionId, ct);
        if (question is null) return Outcome.Fail<QuestionTranslation>(Failure.NotFound, "Question not found.");
        if (question.Archived) return Outcome.Fail<QuestionTranslation>(Failure.Conflict, "Archived questions cannot be edited.");
        if (Validate(input, locale, options.Value) is { } error) return Outcome.Fail<QuestionTranslation>(Failure.Invalid, error);

        var now = clock.GetUtcNow();
        var t = await db.QuestionTranslations.FirstOrDefaultAsync(x => x.QuestionId == questionId && x.Locale == locale, ct);
        var action = "edited";
        if (t is null)
        {
            t = new QuestionTranslation { Id = Guid.NewGuid(), QuestionId = questionId, Locale = locale };
            db.QuestionTranslations.Add(t);
            action = "created";
        }
        t.Title = input.Title.Trim();
        t.ShortAnswer = input.ShortAnswer.Trim();
        t.Level5To7 = input.Level5To7.Trim();
        t.Level8To10 = input.Level8To10.Trim();
        t.Level11To12 = input.Level11To12.Trim();
        t.LearningObjective = (input.LearningObjective ?? string.Empty).Trim();
        t.QuizJson = JsonSerializer.Serialize(input.Quiz ?? [], Json);
        t.Method = input.Method;
        // Alt text and caption go through the same review as the text. Omitted (null) keeps what is stored; empty clears it.
        if (input.ImageAlt is not null) t.ImageAlt = string.IsNullOrWhiteSpace(input.ImageAlt) ? null : input.ImageAlt.Trim();
        if (input.ImageCaption is not null) t.ImageCaption = string.IsNullOrWhiteSpace(input.ImageCaption) ? null : input.ImageCaption.Trim();
        if (locale != options.Value.SourceLanguage)
            t.SourceRevisionSeen = await db.QuestionTranslations.AsNoTracking()
                .Where(x => x.QuestionId == questionId && x.Locale == options.Value.SourceLanguage).Select(x => (int?)x.Revision).FirstOrDefaultAsync(ct);
        t.Engine = string.IsNullOrWhiteSpace(input.Engine) ? null : input.Engine.Trim();
        // Every edit puts the text back into review.
        t.Status = TranslationStatus.MachineDraft;
        t.CheckedById = null; t.CheckedAt = null; t.ApprovedById = null; t.ApprovedAt = null;
        t.Revision++;
        t.AuthorId = actor.Id; t.AuthorName = actor.Name; t.UpdatedAt = now;
        Record(t, action, actor);
        if (!await TrySaveAsync(ct)) return Outcome.Fail<QuestionTranslation>(Failure.Conflict, "The text was changed by someone else. Reload and try again.");
        return Outcome.Success(t);
    }

    public async Task<Outcome<QuestionTranslation>> CheckAsync(Guid questionId, string locale, Actor actor, CancellationToken ct = default)
    {
        if (!actor.CanReview) return Outcome.Fail<QuestionTranslation>(Failure.Forbidden, "Only a Reviewer or Admin can check a translation.");
        var t = await db.QuestionTranslations.FirstOrDefaultAsync(x => x.QuestionId == questionId && x.Locale == locale, ct);
        if (t is null) return Outcome.Fail<QuestionTranslation>(Failure.NotFound, "Translation not found.");
        if (t.Status != TranslationStatus.MachineDraft)
            return Outcome.Fail<QuestionTranslation>(Failure.Conflict, "Only a machine draft can be marked founder-checked.");
        if (string.IsNullOrWhiteSpace(t.LearningObjective))
            return Outcome.Fail<QuestionTranslation>(Failure.Invalid, "A learning objective is required before review.");
        if (!await db.SourceReferences.AnyAsync(s => s.QuestionId == questionId, ct))
            return Outcome.Fail<QuestionTranslation>(Failure.Invalid, "At least one source reference is required before review.");
        if ((await checks.ReportAsync(t, ct)).RequiresAcknowledgement)
            return Outcome.Fail<QuestionTranslation>(Failure.ChecksUnacknowledged, ChecksUnacknowledgedMessage);

        t.Status = TranslationStatus.FounderChecked;
        t.CheckedById = actor.Id; t.CheckedAt = clock.GetUtcNow();
        Record(t, "checked", actor);
        if (!await TrySaveAsync(ct)) return Outcome.Fail<QuestionTranslation>(Failure.Conflict, "The text was changed by someone else. Reload and try again.");
        return Outcome.Success(t);
    }

    public async Task<Outcome<QuestionTranslation>> ApproveAsync(Guid questionId, string locale, Actor actor, CancellationToken ct = default)
    {
        if (!actor.CanReview) return Outcome.Fail<QuestionTranslation>(Failure.Forbidden, "Only a Reviewer or Admin can approve a translation.");
        var t = await db.QuestionTranslations.FirstOrDefaultAsync(x => x.QuestionId == questionId && x.Locale == locale, ct);
        if (t is null) return Outcome.Fail<QuestionTranslation>(Failure.NotFound, "Translation not found.");
        if (t.Status != TranslationStatus.FounderChecked)
            return Outcome.Fail<QuestionTranslation>(Failure.Conflict, "A translation must be founder-checked before it can be approved.");

        // Independence covers whoever last changed the content, not only who wrote the text: a source or metadata change
        // (ResetForChangeAsync) is recorded in the history but does not set AuthorId.
        var lastChange = await db.TranslationRevisions.AsNoTracking()
            .Where(r => r.TranslationId == t.Id && ContentChangeActions.Contains(r.Action))
            .OrderByDescending(r => r.Revision)
            .Select(r => new { r.ActorId }).FirstOrDefaultAsync(ct);
        var selfApproval = t.AuthorId == actor.Id || lastChange?.ActorId == actor.Id;
        if (selfApproval && await staff.AnotherReviewerExistsAsync(actor.Id, ct))
            return Outcome.Fail<QuestionTranslation>(Failure.Forbidden, "Independent review: whoever wrote or last changed the text, its sources or its metadata cannot approve it while another reviewer exists.");
        if ((await checks.ReportAsync(t, ct)).RequiresAcknowledgement)
            return Outcome.Fail<QuestionTranslation>(Failure.ChecksUnacknowledged, ChecksUnacknowledgedMessage);

        t.Status = TranslationStatus.Approved;
        t.ApprovedById = actor.Id; t.ApprovedAt = clock.GetUtcNow();
        Record(t, selfApproval ? "self_approved" : "approved", actor);
        if (!await TrySaveAsync(ct)) return Outcome.Fail<QuestionTranslation>(Failure.Conflict, "The text was changed by someone else. Reload and try again.");
        return Outcome.Success(t);
    }
}
