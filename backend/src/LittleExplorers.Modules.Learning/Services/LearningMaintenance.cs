using LittleExplorers.Modules.Learning.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Learning.Services;

/// <summary>
/// Called by Identity when a profile or its account is hard-deleted (profile deletion, 30-day purge, ADR-0003), so no
/// progress, favourite or event row outlives the child profile. Idempotent.
/// </summary>
internal sealed class LearningDataEraser(LearningDb db) : IProfileDataEraser
{
    public async Task EraseAsync(IReadOnlyCollection<Guid> profileIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profileIds);
        if (profileIds.Count == 0) return;
        var ids = profileIds.ToList();
        await db.ProgressEvents.Where(e => ids.Contains(e.ProfileId)).ExecuteDeleteAsync(ct);
        await db.QuestionProgress.Where(p => ids.Contains(p.ProfileId)).ExecuteDeleteAsync(ct);
        await db.Favorites.Where(f => ids.Contains(f.ProfileId)).ExecuteDeleteAsync(ct);
    }
}

/// <summary>
/// Read side of the family export (F01-R6, decision D6a): what the family generated for its own profiles, with the
/// same scope as <see cref="LearningDataEraser"/>. Newest first, each list capped (<see cref="LearningOptions.ExportMaxRowsPerList"/>).
/// </summary>
internal sealed class LearningDataExporter(LearningDb db, IOptions<LearningOptions> options) : IProfileDataExporter
{
    public async Task<IReadOnlyDictionary<Guid, ProfileLearningExport>> ExportAsync(IReadOnlyCollection<Guid> profileIds, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(profileIds);
        var cap = Math.Max(1, options.Value.ExportMaxRowsPerList);
        var result = new Dictionary<Guid, ProfileLearningExport>();
        foreach (var id in profileIds.Distinct())
        {
            // cap + 1 rows tell whether more exist without counting.
            var progress = await db.QuestionProgress.AsNoTracking().Where(p => p.ProfileId == id)
                .OrderByDescending(p => p.LastOpenedAt).ThenBy(p => p.QuestionId).Take(cap + 1)
                .Select(p => new ExportedProgress(p.QuestionId, p.FirstOpenedAt, p.LastOpenedAt, p.OpenCount, p.MeaningfullyViewedAt,
                    p.BestCorrect, p.LatestCorrect, p.LatestQuizAt, p.QuizTotal, p.QuizAttempts)).ToListAsync(ct);
            var favorites = await db.Favorites.AsNoTracking().Where(f => f.ProfileId == id)
                .OrderByDescending(f => f.AddedAt).ThenBy(f => f.QuestionId).Take(cap + 1)
                .Select(f => new ExportedFavorite(f.QuestionId, f.AddedAt)).ToListAsync(ct);
            var events = await db.ProgressEvents.AsNoTracking().Where(e => e.ProfileId == id)
                .OrderByDescending(e => e.OccurredAt).ThenBy(e => e.Id).Take(cap + 1)
                .Select(e => new ExportedEvent(e.Type, e.QuestionId, e.Language, e.OccurredAt, e.FromQuestionId, e.Correct, e.Total, e.MeaningfullyViewed))
                .ToListAsync(ct);
            var truncated = progress.Count > cap || favorites.Count > cap || events.Count > cap;
            result[id] = new ProfileLearningExport(progress.Take(cap).ToList(), favorites.Take(cap).ToList(), events.Take(cap).ToList(), truncated);
        }
        return result;
    }
}

/// <summary>
/// Retention for raw events (ADR-0007 open question 8, recommended answer: 13 months, then delete). The per-question
/// aggregates and favourites stay; only the raw event rows go.
/// </summary>
public sealed class EventRetentionPurger(LearningDb db, IOptions<LearningOptions> options)
{
    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var cutoff = now.AddMonths(-options.Value.EventRetentionMonths).UtcDateTime;
        return await db.ProgressEvents.Where(e => e.ReceivedAt < cutoff).ExecuteDeleteAsync(ct);
    }
}

/// <summary>Runs <see cref="EventRetentionPurger"/> hourly. A failed run is retried on the next tick.</summary>
public sealed class EventRetentionService(IServiceScopeFactory scopes, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<EventRetentionPurger>().PurgeAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) { break; }
#pragma warning disable CA1031 // a failed run must not stop the loop; the next tick retries
            catch (Exception) { /* swallowed deliberately: retried next hour */ }
#pragma warning restore CA1031
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
