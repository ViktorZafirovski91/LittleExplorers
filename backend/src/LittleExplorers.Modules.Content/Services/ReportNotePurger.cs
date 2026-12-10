using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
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
        // Only closed reports that still hold a note are loaded; the date comparison runs in memory (provider-independent).
        var closed = await db.ContentReports
            .Where(r => r.Note != null && (r.Status == ReportStatus.Resolved || r.Status == ReportStatus.Rejected))
            .ToListAsync(ct);
        var due = closed.Where(r => r.ResolvedAt <= cutoff).ToList();
        foreach (var report in due) report.Note = null;
        if (due.Count > 0) await db.SaveChangesAsync(ct);
        return due.Count;
    }
}

/// <summary>Runs <see cref="ReportNotePurger"/> hourly. A failed run is retried on the next tick.</summary>
public sealed class ReportNotePurgeService(IServiceScopeFactory scopes, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<ReportNotePurger>().PurgeAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) { break; }
#pragma warning disable CA1031 // a failed run must not stop the loop; the next tick retries
            catch (Exception) { /* swallowed deliberately: retried next hour */ }
#pragma warning restore CA1031
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
