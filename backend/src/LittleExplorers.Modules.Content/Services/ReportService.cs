using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>Settings under Content:Reports (ADR-0005).</summary>
public sealed class ReportOptions
{
    /// <summary>Founder switch: when true, anonymous readers cannot report at all (Option 2).</summary>
    public bool RequireSignedIn { get; set; }
    public int PerMinute { get; set; } = 5;
    public int PerDay { get; set; } = 30;
    /// <summary>Months after closing that a reader note is kept (founder decision, ADR-0005).</summary>
    public int NoteRetentionMonths { get; set; } = 12;
}

public sealed record ReportListItem(
    Guid Id, Guid QuestionId, string Locale, string ReasonCode, string? Note, int ReportCount, string Status,
    int RevisionAtReport, int? ResolutionRevision, DateTimeOffset CreatedAt, DateTimeOffset LastReportedAt);

public sealed record ReportEventView(string Action, Guid ActorId, string ActorName, string? Note, DateTimeOffset At);

public sealed record ReportTranslationInfo(Guid Id, int CurrentRevision, string Status, bool QuestionArchived);

public sealed record ReportDetail(
    ContentReport Report, IReadOnlyList<ReportEventView> Events, ReportTranslationInfo? Translation);

/// <summary>
/// Reader error reports and their triage (ADR-0005). Never edits translation text: a resolved report only
/// links to the revision the editors created through the normal workflow.
/// </summary>
public sealed class ReportService(ContentDb db, TimeProvider clock)
{
    public const int MaxNoteLength = 280;
    public const int MaxStaffNoteLength = 1000;
    public const int MaxOpenNotedPerTranslation = 5;
    public const int MaxActorNameLength = 256;
    private const int ListLimit = 500;

    /// <summary>Strips control characters and surrounding whitespace; empty becomes null.</summary>
    internal static string? CleanNote(string? note)
    {
        if (note is null) return null;
        var cleaned = string.Concat(note.Where(c => !char.IsControl(c) && !IsInvisibleFormatting(c))).Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    /// <summary>Bidi controls, zero-width characters, BOM and line/paragraph separators (spoofing and layout tricks).</summary>
    private static bool IsInvisibleFormatting(char c) =>
        c is >= '\u202A' and <= '\u202E' or >= '\u2066' and <= '\u2069' or '\u200E' or '\u200F'
            or >= '\u200B' and <= '\u200D' or '\u2060' or '\uFEFF' or '\u2028' or '\u2029';

    private static string? Truncate(string? value, int max) => value is not null && value.Length > max ? value[..max] : value;

    /// <summary>
    /// Records a report. The result never tells the caller whether the report was new, collapsed or dropped
    /// by the cap: only validation errors and "no such question or language" are distinguishable.
    /// </summary>
    public async Task<Outcome<bool>> SubmitAsync(
        Guid questionId, string? reasonCode, string? locale, int? revision, string? note, bool signedIn, CancellationToken ct = default)
    {
        if (reasonCode is null || !ReportReasons.All.Contains(reasonCode))
            return Outcome.Fail<bool>(Failure.Invalid, "Reason must be one of: " + string.Join(", ", ReportReasons.All) + ".");
        if (string.IsNullOrWhiteSpace(locale) || locale.Length > 8) return Outcome.Fail<bool>(Failure.Invalid, "Locale is required.");
        var cleaned = CleanNote(note);
        if (cleaned is not null && !signedIn) return Outcome.Fail<bool>(Failure.Invalid, "A note can only be added when signed in.");
        if (cleaned is { Length: > MaxNoteLength }) return Outcome.Fail<bool>(Failure.Invalid, $"The note may be at most {MaxNoteLength} characters.");

        var translation = await (from t in db.QuestionTranslations.AsNoTracking()
                                 join q in db.Questions.AsNoTracking() on t.QuestionId equals q.Id
                                 where q.Id == questionId && !q.Archived && t.Locale == locale
                                 select new { t.Id, t.Revision }).FirstOrDefaultAsync(ct);
        if (translation is null) return Outcome.Fail<bool>(Failure.NotFound, "Not found.");

        // The client-supplied revision is ignored: always the translation's current revision at report time.
        var seen = translation.Revision;
        var now = clock.GetUtcNow();

        if (cleaned is null)
        {
            if (await CollapseAsync(questionId, locale, reasonCode, now, ct)) return Outcome.Success(true);
            db.ContentReports.Add(NewReport(questionId, locale, translation.Id, seen, reasonCode, null, now));
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException ex) when (DbErrors.IsUniqueViolation(ex))
            {
                // A concurrent request opened the same report first: fold into it.
                db.ChangeTracker.Clear();
                await CollapseAsync(questionId, locale, reasonCode, now, ct);
            }
            return Outcome.Success(true);
        }

        // Noted reports are never collapsed; a cap bounds the noise (extra ones are accepted and dropped).
        var openNoted = await db.ContentReports.CountAsync(r => r.QuestionId == questionId && r.Locale == locale
            && r.Status == ReportStatus.Open && r.Note != null, ct);
        if (openNoted >= MaxOpenNotedPerTranslation) return Outcome.Success(true);
        db.ContentReports.Add(NewReport(questionId, locale, translation.Id, seen, reasonCode, cleaned, now));
        await db.SaveChangesAsync(ct);
        return Outcome.Success(true);
    }

    private async Task<bool> CollapseAsync(Guid questionId, string locale, string reasonCode, DateTimeOffset now, CancellationToken ct) =>
        await db.ContentReports
            .Where(r => r.QuestionId == questionId && r.Locale == locale && r.ReasonCode == reasonCode
                && r.Status == ReportStatus.Open && r.Note == null)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.ReportCount, r => r.ReportCount + 1)
                .SetProperty(r => r.LastReportedAt, now), ct) > 0;

    private static ContentReport NewReport(Guid questionId, string locale, Guid translationId, int revision, string reason, string? note, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(), QuestionId = questionId, Locale = locale, TranslationId = translationId, RevisionAtReport = revision,
        ReasonCode = reason, Note = note, ReportCount = 1, Status = ReportStatus.Open, CreatedAt = now, LastReportedAt = now,
    };

    public async Task<Outcome<IReadOnlyList<ReportListItem>>> ListAsync(string? status, string? locale, string? reason, CancellationToken ct = default)
    {
        if (status is not null && !ReportStatus.All.Contains(status)) return Outcome.Fail<IReadOnlyList<ReportListItem>>(Failure.Invalid, "Unknown status.");
        if (reason is not null && !ReportReasons.All.Contains(reason)) return Outcome.Fail<IReadOnlyList<ReportListItem>>(Failure.Invalid, "Unknown reason.");
        // Default view is the work queue (open + triaged); closed reports only when asked for by status.
        var query = db.ContentReports.AsNoTracking()
            .Where(r => (status == null ? (r.Status == ReportStatus.Open || r.Status == ReportStatus.Triaged) : r.Status == status)
                && (locale == null || r.Locale == locale) && (reason == null || r.ReasonCode == reason));
        IReadOnlyList<ReportListItem> list;
        if (db.Database.IsNpgsql())
        {
            list = await query.OrderByDescending(r => r.LastReportedAt).Take(ListLimit)
                .Select(r => new ReportListItem(r.Id, r.QuestionId, r.Locale, r.ReasonCode, r.Note, r.ReportCount, r.Status,
                    r.RevisionAtReport, r.ResolutionRevision, r.CreatedAt, r.LastReportedAt))
                .ToListAsync(ct);
        }
        else
        {
            // SQLite (tests) cannot ORDER BY DateTimeOffset: filter in SQL, order and cap in memory.
            var rows = await query
                .Select(r => new ReportListItem(r.Id, r.QuestionId, r.Locale, r.ReasonCode, r.Note, r.ReportCount, r.Status,
                    r.RevisionAtReport, r.ResolutionRevision, r.CreatedAt, r.LastReportedAt))
                .ToListAsync(ct);
            list = [.. rows.OrderByDescending(r => r.LastReportedAt).Take(ListLimit)];
        }
        return Outcome.Success(list);
    }

    public async Task<Outcome<ReportDetail>> GetAsync(Guid id, CancellationToken ct = default)
    {
        var report = await db.ContentReports.AsNoTracking().FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return Outcome.Fail<ReportDetail>(Failure.NotFound, "Not found.");
        var events = (await db.ContentReportEvents.AsNoTracking().Where(e => e.ReportId == id).ToListAsync(ct))
            .OrderBy(e => e.At).Select(e => new ReportEventView(e.Action, e.ActorId, e.ActorName, e.Note, e.At)).ToList();
        var info = await (from t in db.QuestionTranslations.AsNoTracking()
                          join q in db.Questions.AsNoTracking() on t.QuestionId equals q.Id
                          where t.Id == report.TranslationId
                          select new { t.Id, t.Revision, t.Status, q.Archived }).FirstOrDefaultAsync(ct);
        var translation = info is null ? null : new ReportTranslationInfo(info.Id, info.Revision, Endpoints.CmsEndpoints.ToWire(info.Status), info.Archived);
        return Outcome.Success(new ReportDetail(report, events, translation));
    }

    public Task<Outcome<bool>> TriageAsync(Guid id, string? note, Actor actor, CancellationToken ct = default) =>
        CloseOrTriageAsync(id, "triaged", note, actor, noteRequired: false, ct);

    public Task<Outcome<bool>> ResolveAsync(Guid id, string? note, Actor actor, CancellationToken ct = default) =>
        CloseOrTriageAsync(id, "resolved", note, actor, noteRequired: true, ct);

    public Task<Outcome<bool>> RejectAsync(Guid id, string? note, Actor actor, CancellationToken ct = default) =>
        CloseOrTriageAsync(id, "rejected", note, actor, noteRequired: true, ct);

    private async Task<Outcome<bool>> CloseOrTriageAsync(Guid id, string action, string? rawNote, Actor actor, bool noteRequired, CancellationToken ct)
    {
        var note = rawNote is null ? null : string.Concat(rawNote.Where(c => !char.IsControl(c) || c is '\n' or '\r' or '\t')).Trim();
        if (string.IsNullOrEmpty(note)) note = null;
        if (noteRequired && note is null) return Outcome.Fail<bool>(Failure.Invalid, "A note is required.");
        if (note is { Length: > MaxStaffNoteLength }) return Outcome.Fail<bool>(Failure.Invalid, $"The note may be at most {MaxStaffNoteLength} characters.");

        var report = await db.ContentReports.FirstOrDefaultAsync(r => r.Id == id, ct);
        if (report is null) return Outcome.Fail<bool>(Failure.NotFound, "Not found.");
        if (report.ReasonCode == ReportReasons.Inappropriate && !actor.CanReview)
            return Outcome.Fail<bool>(Failure.Forbidden, "Reports marked inappropriate are handled by a Reviewer or Admin.");
        if (report.Status is ReportStatus.Resolved or ReportStatus.Rejected)
            return Outcome.Fail<bool>(Failure.Conflict, "This report is already closed.");
        if (action == "triaged" && report.Status != ReportStatus.Open)
            return Outcome.Fail<bool>(Failure.Conflict, "This report has already been triaged.");

        var now = clock.GetUtcNow();
        if (action == "triaged")
        {
            report.Status = ReportStatus.Triaged;
            report.TriagedBy = actor.Id;
            report.TriagedAt = now;
        }
        else
        {
            if (action == "resolved")
            {
                var current = await db.QuestionTranslations.AsNoTracking().Where(t => t.Id == report.TranslationId)
                    .Select(t => (int?)t.Revision).FirstOrDefaultAsync(ct);
                if (current is null || current <= report.RevisionAtReport)
                    return Outcome.Fail<bool>(Failure.Conflict, "Resolve needs a newer revision of the text: edit the translation first, or reject the report.");
                report.ResolutionRevision = current;
            }
            report.Status = action;
            report.ResolvedBy = actor.Id;
            report.ResolvedByName = Truncate(actor.Name, MaxActorNameLength);
            report.ResolvedAt = now;
            report.ResolutionNote = note;
        }
        db.ContentReportEvents.Add(new ContentReportEvent
        {
            Id = Guid.NewGuid(), ReportId = id, Action = action, ActorId = actor.Id, ActorName = Truncate(actor.Name, MaxActorNameLength)!, Note = note, At = now,
        });
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateConcurrencyException) { return Outcome.Fail<bool>(Failure.Conflict, "The report was changed by someone else. Reload and try again."); }
        return Outcome.Success(true);
    }
}
