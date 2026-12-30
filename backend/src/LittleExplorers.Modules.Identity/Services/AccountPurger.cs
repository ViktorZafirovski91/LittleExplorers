using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity.Services;

/// <summary>Hard-deletes accounts whose deletion grace period has elapsed (ADR-0003).</summary>
public sealed class AccountPurger(IdentityDb db, IOptions<FamilyOptions> options, IEnumerable<IProfileDataEraser> erasers)
{
    public async Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var cutoff = now.AddDays(-options.Value.DeletionGraceDays);
        // Only accounts with a pending deletion are loaded; the date comparison runs in memory (provider-independent).
        var pending = await db.Users.Where(u => u.DeletionRequestedAt != null).ToListAsync(ct);
        var due = pending.Where(u => u.DeletionRequestedAt <= cutoff).ToList();
        if (due.Count == 0) return 0;
        var ids = due.Select(u => u.Id).ToList();
        var profiles = await db.ChildProfiles.Where(p => ids.Contains(p.FamilyId)).ToListAsync(ct);
        // Other modules' child data goes first: if one fails the account stays and the next run retries (nothing is orphaned).
        var profileIds = profiles.Select(p => p.Id).ToList();
        if (profileIds.Count > 0)
            foreach (var eraser in erasers) await eraser.EraseAsync(profileIds, ct);
        // Delete dependants explicitly so this works regardless of provider cascade support.
        db.ChildProfiles.RemoveRange(profiles);
        db.RefreshTokens.RemoveRange(await db.RefreshTokens.Where(t => ids.Contains(t.UserId)).ToListAsync(ct));
        db.ConsentRecords.RemoveRange(await db.ConsentRecords.Where(c => ids.Contains(c.FamilyId)).ToListAsync(ct));
        db.Users.RemoveRange(due);
        await db.SaveChangesAsync(ct);
        return due.Count;
    }
}

public sealed class AccountPurgeService(IServiceScopeFactory scopes, TimeProvider clock) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        using var timer = new PeriodicTimer(TimeSpan.FromHours(1));
        do
        {
            try
            {
                using var scope = scopes.CreateScope();
                await scope.ServiceProvider.GetRequiredService<AccountPurger>().PurgeAsync(clock.GetUtcNow(), stoppingToken);
                await scope.ServiceProvider.GetRequiredService<RefreshTokenService>().PurgeAsync(clock.GetUtcNow(), stoppingToken);
            }
            catch (OperationCanceledException) { break; }
#pragma warning disable CA1031 // a failed run must not stop the loop; the next tick retries
            catch (Exception) { /* swallowed deliberately: retried next hour */ }
#pragma warning restore CA1031
        }
        while (await timer.WaitForNextTickAsync(stoppingToken));
    }
}
