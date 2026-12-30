using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.Modules.Learning.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Npgsql;

namespace LittleExplorers.Modules.Learning.Services;

/// <summary>Retries ran out under heavy parallel writes to one profile; the caller answers 409 and the client retries (events are idempotent).</summary>
internal sealed class IngestionConflictException : Exception;

/// <summary>
/// Stores a validated batch and updates the per-question aggregates in one transaction (one SaveChanges).
/// Idempotent per (profile, event id): a repeated event is counted as a duplicate and changes nothing.
/// "Meaningfully viewed" (F04-R7, ADR-0007 open question 1, recommended answer): the client sends
/// <c>meaningfullyViewed=true</c> when the child stayed 15 s on the screen or scrolled to the end of the shown level;
/// the server additionally treats a started quiz as meaningful. The threshold itself lives in the client.
/// </summary>
internal sealed partial class ProgressRecorder(LearningDb db, ILogger<ProgressRecorder> log)
{
    private const int Attempts = 12;

    public async Task<(int Accepted, int Duplicates)> RecordAsync(
        Guid profileId, List<ValidEvent> events, DateTime receivedAtUtc, CancellationToken ct)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                return await TryRecordAsync(profileId, events, receivedAtUtc, ct);
            }
            // Two requests touched the same aggregate row at once (or inserted the same new row): start over. The events
            // that already committed are then found as duplicates, so the retry is safe.
            catch (DbUpdateException ex) when (IsConflict(ex) && attempt < Attempts)
            {
                db.ChangeTracker.Clear();
                // Jittered back-off so parallel writers of one profile stop colliding in lockstep.
                await Task.Delay(Random.Shared.Next(2, 10 + (attempt * 8)), ct);
            }
            catch (DbUpdateException ex) when (IsConflict(ex))
            {
                throw new IngestionConflictException();
            }
            catch (DbUpdateException ex)
            {
                // Not a write race (e.g. a constraint or connection problem): never retried, never hidden as a 409.
                // Only the exception type is logged, never event data.
                LogUnexpected(log, (ex.InnerException ?? ex).GetType().Name);
                throw;
            }
        }
    }

    /// <summary>A concurrency conflict or a unique-key violation: the only failures that mean "another writer got there first".</summary>
    internal static bool IsConflict(DbUpdateException ex) =>
        ex is DbUpdateConcurrencyException
        || ex.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation }
        // SQLite (used by the in-memory test host) has no SqlState; its message names the violated constraint.
        || (ex.InnerException is { } inner && inner.GetType().Name == "SqliteException"
            && inner.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal));

    [LoggerMessage(Level = LogLevel.Error, Message = "Progress write failed with a non-conflict database error ({ExceptionType})")]
    private static partial void LogUnexpected(ILogger log, string exceptionType);

    private async Task<(int Accepted, int Duplicates)> TryRecordAsync(
        Guid profileId, List<ValidEvent> events, DateTime receivedAtUtc, CancellationToken ct)
    {
        var ids = events.Select(e => e.Id).Distinct().ToList();
        var known = await db.ProgressEvents.AsNoTracking()
            .Where(e => e.ProfileId == profileId && ids.Contains(e.Id)).Select(e => e.Id).ToListAsync(ct);
        var seen = new HashSet<Guid>(known);
        var fresh = events.Where(e => seen.Add(e.Id)).ToList();
        if (fresh.Count == 0) return (0, events.Count);

        var questionIds = fresh.Where(e => e.Type != EventTypes.FavoriteAdded).Select(e => e.QuestionId).Distinct().ToList();
        var rows = await db.QuestionProgress.Where(p => p.ProfileId == profileId && questionIds.Contains(p.QuestionId))
            .ToDictionaryAsync(p => p.QuestionId, ct);

        // Oldest first, so an offline queue uploaded in one batch produces the same aggregates as live events.
        foreach (var e in fresh.OrderBy(x => x.OccurredAt))
        {
            db.ProgressEvents.Add(new ProgressEvent
            {
                Id = e.Id, ProfileId = profileId, Type = e.Type, QuestionId = e.QuestionId, Language = e.Language,
                OccurredAt = e.OccurredAt, ReceivedAt = receivedAtUtc, FromQuestionId = e.FromQuestionId,
                Correct = e.Correct, Total = e.Total, MeaningfullyViewed = e.MeaningfullyViewed,
            });
            if (e.Type == EventTypes.FavoriteAdded) continue; // favourites live in their own table (PUT /favorites)

            if (!rows.TryGetValue(e.QuestionId, out var row))
            {
                row = new QuestionProgress { ProfileId = profileId, QuestionId = e.QuestionId };
                db.QuestionProgress.Add(row);
                rows[e.QuestionId] = row;
            }
            Apply(row, e);
        }
        await db.SaveChangesAsync(ct);
        return (fresh.Count, events.Count - fresh.Count);
    }

    private static void Apply(QuestionProgress row, ValidEvent e)
    {
        row.Version++;
        switch (e.Type)
        {
            case EventTypes.QuestionOpened or EventTypes.RelatedQuestionOpened:
                row.OpenCount++;
                row.FirstOpenedAt = Min(row.FirstOpenedAt, e.OccurredAt);
                row.LastOpenedAt = row.LastOpenedAt is { } last && last > e.OccurredAt ? last : e.OccurredAt;
                if (e.MeaningfullyViewed == true) row.MeaningfullyViewedAt = Min(row.MeaningfullyViewedAt, e.OccurredAt);
                break;
            case EventTypes.QuizStarted:
                row.MeaningfullyViewedAt = Min(row.MeaningfullyViewedAt, e.OccurredAt);
                break;
            case EventTypes.QuizCompleted:
                row.MeaningfullyViewedAt = Min(row.MeaningfullyViewedAt, e.OccurredAt);
                row.QuizAttempts++;
                // If the quiz changed size between releases the old best is not comparable, so it restarts.
                row.BestCorrect = row.QuizTotal == e.Total && row.BestCorrect is { } best ? Math.Max(best, e.Correct!.Value) : e.Correct;
                row.QuizTotal = e.Total;
                if (row.LatestQuizAt is null || e.OccurredAt >= row.LatestQuizAt)
                {
                    row.LatestCorrect = e.Correct;
                    row.LatestQuizAt = e.OccurredAt;
                }
                break;
            default:
                break;
        }
    }

    private static DateTime Min(DateTime? current, DateTime candidate) =>
        current is { } c && c < candidate ? c : candidate;
}
