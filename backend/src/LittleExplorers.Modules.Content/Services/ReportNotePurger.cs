using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>
/// Retention for reader notes (ADR-0005, founder decision 2): the free-text note of a resolved or rejected report is
/// deleted 12 months after the report was closed. The report row, its counts, reason, status and the staff history stay.
/// Open and triaged reports are never touched.
/// </summary>
public sealed class ReportNotePurger(ContentDb db, IOptions<ReportOptions> options)
{
    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var cutoff = now.AddMonths(-options.Value.NoteRetentionMonths);
        var closed = db.ContentReports
            .Where(r => r.Note != null && (r.Status == ReportStatus.Resolved || r.Status == ReportStatus.Rejected));
        if (db.Database.IsNpgsql())
        {
            // Production path: the date comparison and the update both run in SQL; nothing is loaded into memory.
            return await closed.Where(r => r.ResolvedAt <= cutoff).ExecuteUpdateAsync(s => s.SetProperty(r => r.Note, (string?)null), ct);
        }
        // SQLite (test host) cannot compare DateTimeOffset in SQL, so only that provider filters the date in memory.
        var due = (await closed.ToListAsync(ct)).Where(r => r.ResolvedAt <= cutoff).ToList();
        foreach (var report in due) report.Note = null;
        if (due.Count > 0) await db.SaveChangesAsync(ct);
        return due.Count;
    }
}

/// <summary>Runs <see cref="ReportNotePurger"/> hourly. A failed run is logged (no note content) and retried on the next tick.</summary>
public sealed partial class ReportNotePurgeService(IServiceScopeFactory scopes, TimeProvider clock, ILogger<ReportNotePurgeService> log) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                var purged = await scope.ServiceProvider.GetRequiredService<ReportNotePurger>().PurgeAsync(clock.GetUtcNow(), stoppingToken);
                if (purged > 0) LogPurged(log, purged);
            }
            catch (OperationCanceledException) { break; }
#pragma warning disable CA1031 // a failed run must not stop the loop; it is logged and the next tick retries
            catch (Exception ex) { LogFailed(log, ex); }
#pragma warning restore CA1031
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }

    [LoggerMessage(Level = LogLevel.Information, Message = "Report note purge cleared {Count} expired note(s)")]
    private static partial void LogPurged(ILogger log, int count);

    [LoggerMessage(Level = LogLevel.Warning, Message = "Report note purge failed; notes past retention stay until a run succeeds (retry in 1 hour)")]
    private static partial void LogFailed(ILogger log, Exception ex);
}
