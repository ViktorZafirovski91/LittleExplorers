using System.Text.Json;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Content.Services;

public sealed record AckInfo(string By, DateTimeOffset At, string Note);

/// <summary>The current check result of one translation (ADR-0006 decision 6). Derived on every read, never stored.</summary>
public sealed record CheckReport(
    int Revision, int? SourceRevision, IReadOnlyList<Finding> Findings, string? MaxSeverity, AckInfo? Acknowledgement, bool RequiresAcknowledgement);

public sealed record CheckSummary(int Errors, int Warnings, bool Acknowledged);

/// <summary>
/// Runs <see cref="TranslationChecker"/> against the database state (source text, active glossary) and handles reviewer
/// acknowledgements (ADR-0006). Findings are computed on read; only acknowledgements are stored, append-only.
/// </summary>
public sealed class TranslationChecks(ContentDb db, IOptions<ContentOptions> options, TimeProvider clock)
{
    internal const int MinNoteLength = 10;
    internal const int MaxNoteLength = 1000;

    public async Task<IReadOnlyList<GlossaryEntry>> ActiveGlossaryAsync(CancellationToken ct = default)
    {
        var terms = await db.GlossaryTerms.AsNoTracking().Where(g => g.Active).ToListAsync(ct);
        return terms.OrderBy(g => g.MkTermKey, StringComparer.Ordinal)
            .Select(g => new GlossaryEntry(g.MkTerm, JsonSerializer.Deserialize<string[]>(g.EnAcceptedJson, TranslationWorkflow.Json) ?? [], g.MatchMode == GlossaryMatchModes.Prefix))
            .ToList();
    }

    private static CheckReport Evaluate(QuestionTranslation t, QuestionTranslation? source, IReadOnlyList<GlossaryEntry> glossary, IEnumerable<TranslationCheckAck> acks, string sourceLanguage)
    {
        var isSource = t.Locale == sourceLanguage;
        var findings = TranslationChecker.Check(
            isSource || source is null ? null : TextSet.From(source), TextSet.From(t), glossary,
            isSource ? null : source?.Revision, isSource ? null : t.SourceRevisionSeen);
        var gating = findings.Any(f => Severities.Gates(f.Severity));
        var fingerprint = TranslationChecker.Fingerprint(findings);
        // An acknowledgement only counts for this exact revision and these exact findings.
        var ack = !gating ? null : acks
            .Where(a => a.TranslationId == t.Id && a.Revision == t.Revision && a.FindingsFingerprint == fingerprint)
            .OrderByDescending(a => a.At).ThenBy(a => a.Id).FirstOrDefault();
        return new CheckReport(
            t.Revision, isSource ? null : source?.Revision, findings,
            findings.Count == 0 ? null : findings.MaxBy(f => Severities.Rank(f.Severity))!.Severity,
            ack is null ? null : new AckInfo(ack.ActorName, ack.At, ack.Note),
            gating && ack is null);
    }

    /// <summary>The check report for one translation, or null when it does not exist.</summary>
    public async Task<CheckReport?> ReportAsync(Guid questionId, string locale, CancellationToken ct = default)
    {
        var t = await db.QuestionTranslations.AsNoTracking().FirstOrDefaultAsync(x => x.QuestionId == questionId && x.Locale == locale, ct);
        return t is null ? null : await ReportAsync(t, ct);
    }

    /// <summary>The check report for an already loaded translation.</summary>
    public async Task<CheckReport> ReportAsync(QuestionTranslation t, CancellationToken ct = default)
    {
        var sourceLanguage = options.Value.SourceLanguage;
        var source = t.Locale == sourceLanguage ? null
            : await db.QuestionTranslations.AsNoTracking().FirstOrDefaultAsync(x => x.QuestionId == t.QuestionId && x.Locale == sourceLanguage, ct);
        var glossary = await ActiveGlossaryAsync(ct);
        var acks = await db.TranslationCheckAcks.AsNoTracking().Where(a => a.TranslationId == t.Id && a.Revision == t.Revision).ToListAsync(ct);
        return Evaluate(t, source, glossary, acks, sourceLanguage);
    }

    /// <summary>Check summaries (counts and whether acknowledged) for every translation of the given questions, keyed by translation id.</summary>
    public async Task<Dictionary<Guid, CheckSummary>> SummariesAsync(IReadOnlyCollection<Guid> questionIds, CancellationToken ct = default) =>
        await SummariesAsync(await db.QuestionTranslations.AsNoTracking().Where(t => questionIds.Contains(t.QuestionId)).ToListAsync(ct), ct);

    /// <summary>Same, for translations the caller has already loaded (avoids a second read).</summary>
    public async Task<Dictionary<Guid, CheckSummary>> SummariesAsync(IReadOnlyList<QuestionTranslation> translations, CancellationToken ct = default)
    {
        var sourceLanguage = options.Value.SourceLanguage;
        var glossary = await ActiveGlossaryAsync(ct);
        var ids = translations.Select(t => t.Id).ToList();
        var acks = await db.TranslationCheckAcks.AsNoTracking().Where(a => ids.Contains(a.TranslationId)).ToListAsync(ct);
        var sources = translations.Where(t => t.Locale == sourceLanguage).ToDictionary(t => t.QuestionId);
        return translations.ToDictionary(t => t.Id, t =>
        {
            sources.TryGetValue(t.QuestionId, out var source);
            var report = Evaluate(t, source, glossary, acks, sourceLanguage);
            var errors = report.Findings.Count(f => f.Severity == Severities.Error);
            var warnings = report.Findings.Count(f => f.Severity == Severities.Warning);
            return new CheckSummary(errors, warnings, errors + warnings > 0 && !report.RequiresAcknowledgement);
        });
    }

    /// <summary>Records that a reviewer saw the current findings and goes ahead anyway. Idempotent for the same revision and findings.</summary>
    public async Task<Outcome<CheckReport>> AcknowledgeAsync(Guid questionId, string locale, string? note, Actor actor, CancellationToken ct = default)
    {
        if (!actor.CanReview) return Outcome.Fail<CheckReport>(Failure.Forbidden, "Only a Reviewer or Admin can acknowledge check findings.");
        var trimmed = note?.Trim() ?? string.Empty;
        if (trimmed.Length < MinNoteLength || trimmed.Length > MaxNoteLength)
            return Outcome.Fail<CheckReport>(Failure.Invalid, $"A note of {MinNoteLength}-{MaxNoteLength} characters is required.");
        var t = await db.QuestionTranslations.AsNoTracking().FirstOrDefaultAsync(x => x.QuestionId == questionId && x.Locale == locale, ct);
        if (t is null) return Outcome.Fail<CheckReport>(Failure.NotFound, "Translation not found.");

        var report = await ReportAsync(t, ct);
        if (!report.Findings.Any(f => Severities.Gates(f.Severity)))
            return Outcome.Fail<CheckReport>(Failure.Conflict, "There are no findings to acknowledge.");
        if (!report.RequiresAcknowledgement) return Outcome.Success(report); // already acknowledged: nothing new to record

        var ack = new TranslationCheckAck
        {
            Id = Guid.NewGuid(), TranslationId = t.Id, Revision = t.Revision, FindingsFingerprint = TranslationChecker.Fingerprint(report.Findings),
            ActorId = actor.Id, ActorName = actor.Name, Note = trimmed, At = clock.GetUtcNow(),
        };
        db.TranslationCheckAcks.Add(ack);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException)
        {
            // A parallel identical acknowledgement won the race (unique index): keep theirs, report the current state.
            db.Entry(ack).State = EntityState.Detached;
            var current = await ReportAsync(t, ct);
            if (current.RequiresAcknowledgement) throw; // not the duplicate case: a real failure
            return Outcome.Success(current);
        }
        return Outcome.Success(report with { Acknowledgement = new AckInfo(ack.ActorName, ack.At, ack.Note), RequiresAcknowledgement = false });
    }
}
