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
