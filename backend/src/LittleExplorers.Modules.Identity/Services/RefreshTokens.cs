using System.Security.Cryptography;
using System.Text;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity.Services;

/// <summary>Refresh-token settings (ADR-0010), bound to the "Identity" configuration section.</summary>
public sealed class RefreshTokenOptions
{
    /// <summary>Sliding lifetime: every rotation issues a token valid for this many days.</summary>
    public int RefreshTokenDays { get; set; } = 30;
    /// <summary>A just-used token presented again within this many seconds gets one sibling successor instead of triggering reuse revocation.</summary>
    public int RefreshReuseGraceSeconds { get; set; } = 20;
    /// <summary>Rows expired or revoked longer ago than this are deleted by the hourly job.</summary>
    public int RefreshPurgeRetentionDays { get; set; } = 7;
    /// <summary>
    /// Rollout switch: while true, a still-valid stateless ticket issued before ADR-0010 is exchanged once for a stored token.
    /// Set it to false (or set <see cref="LegacyRefreshTicketsUntil"/>) about 30 days after deploy, when every old ticket has expired anyway.
    /// </summary>
    public bool LegacyRefreshTickets { get; set; } = true;
    /// <summary>Optional hard end of the legacy exchange (UTC); at or after this instant legacy tickets are refused even if the flag is on.</summary>
    public DateTimeOffset? LegacyRefreshTicketsUntil { get; set; }
    /// <summary>Maximum live token families (signed-in devices) per user; a login or legacy exchange beyond it revokes the least recently rotated family. 0 or less disables the cap.</summary>
    public int MaxRefreshFamilies { get; set; } = 20;
}

/// <summary>The user and the new raw refresh token produced by a successful rotation.</summary>
internal sealed record RefreshOutcome(FamilyAccount User, string RefreshToken);

/// <summary>
/// Stateful refresh tokens with single-use rotation and reuse detection (ADR-0010). Only SHA-256 hashes are stored;
/// raw tokens, hashes and request bodies are never logged (log lines carry row, family and user ids only).
/// </summary>
internal sealed partial class RefreshTokenService(
    IdentityDb db, UserManager<FamilyAccount> users, SignInManager<FamilyAccount> signIn, IOptionsMonitor<BearerTokenOptions> bearer,
    IOptions<RefreshTokenOptions> options, TimeProvider clock, ILogger<RefreshTokenService> log)
{
    private const int MaxTokenLength = 4096; // legacy protected tickets are a few hundred characters
    private RefreshTokenOptions Opt => options.Value;

    /// <summary>Starts a new family (a login) and returns its first raw token.</summary>
    public async Task<string> StartFamilyAsync(FamilyAccount user, CancellationToken ct = default)
    {
        var stamp = await users.GetSecurityStampAsync(user) ?? string.Empty;
        var now = clock.GetUtcNow().UtcDateTime;
        await EnforceFamilyCapAsync(user.Id, now, ct);
        var (row, raw) = NewRow(user.Id, Guid.NewGuid(), null, now, stamp);
        db.RefreshTokens.Add(row);
        await db.SaveChangesAsync(ct);
        return raw;
    }

    /// <summary>Consumes a presented token. Returns null for every rejection (the caller answers 401).</summary>
    public async Task<RefreshOutcome?> RotateAsync(string presented, CancellationToken ct = default)
    {
        if (presented.Length == 0 || presented.Length > MaxTokenLength) return null;
        var now = clock.GetUtcNow().UtcDateTime;
        var hash = Hash(presented);
        var row = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, ct)
                  ?? await AdoptLegacyTicketAsync(presented, hash, now, ct);
        if (row is null || row.RevokedAt is not null || row.ExpiresAt <= now) return null;
        if (await users.FindByIdAsync(row.UserId.ToString()) is not { } user)
        {
            await RevokeFamilyAsync(row.FamilyId, now, ct); // deleted account
            return null;
        }
        if (!string.Equals(row.SecurityStamp, await users.GetSecurityStampAsync(user), StringComparison.Ordinal)) return null;
        if (!await MaySignInAsync(user))
        {
            await RevokeFamilyAsync(row.FamilyId, now, ct); // locked out, email unconfirmed or otherwise barred: same rules as Login
            return null;
        }

        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Single use: one conditional UPDATE decides the winner (no read-then-write), identical on PostgreSQL and SQLite.
        var claimed = await db.RefreshTokens
            .Where(t => t.Id == row.Id && t.UsedAt == null && t.RevokedAt == null && t.ExpiresAt > now)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.UsedAt, now), ct);
        if (claimed == 1)
        {
            var (next, raw) = NewRow(user.Id, row.FamilyId, row.Id, now, row.SecurityStamp);
            db.RefreshTokens.Add(next);
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            return new RefreshOutcome(user, raw);
        }

        var current = await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.Id == row.Id, ct);
        if (current is null || current.RevokedAt is not null || current.ExpiresAt <= now || current.UsedAt is not { } usedAt)
            return null; // revoked, expired or purged between the read and the update
        if (now - usedAt <= TimeSpan.FromSeconds(Opt.RefreshReuseGraceSeconds))
        {
            // Only the hash is stored, so the earlier successor cannot be re-read: issue ONE sibling under the same parent.
            var grace = await db.RefreshTokens
                .Where(t => t.Id == current.Id && t.GraceReplayedAt == null && t.RevokedAt == null)
                .ExecuteUpdateAsync(s => s.SetProperty(t => t.GraceReplayedAt, now), ct);
            if (grace == 1)
            {
                var (sibling, raw) = NewRow(user.Id, current.FamilyId, current.Id, now, current.SecurityStamp);
                db.RefreshTokens.Add(sibling);
                await db.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
                GraceReplay(log, current.Id, current.FamilyId);
                return new RefreshOutcome(user, raw);
            }
        }
        // Used and past the grace, or a second replay inside it: treat as theft and end the whole family.
        await db.RefreshTokens.Where(t => t.FamilyId == current.FamilyId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
        await tx.CommitAsync(ct);
        ReuseDetected(log, current.Id, current.FamilyId, current.UserId);
        return null;
    }

    /// <summary>Revokes every family of the user (logout, password reset, deletion request, staff disable).</summary>
    public Task<int> RevokeAllAsync(Guid userId, CancellationToken ct = default)
    {
        var now = clock.GetUtcNow().UtcDateTime;
        return db.RefreshTokens.Where(t => t.UserId == userId && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    // Same gate Login applies (CheckPasswordSignInAsync -> PreSignInCheck): CanSignIn (confirmed email) and not locked out.
    private async Task<bool> MaySignInAsync(FamilyAccount user) => await signIn.CanSignInAsync(user) && !await users.IsLockedOutAsync(user);

    private Task<int> RevokeFamilyAsync(Guid familyId, DateTime now, CancellationToken ct) =>
        db.RefreshTokens.Where(t => t.FamilyId == familyId && t.RevokedAt == null).ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);

    // Keeps at most MaxRefreshFamilies - 1 live families so the one about to be created fits; evicts the least recently rotated.
    private async Task EnforceFamilyCapAsync(Guid userId, DateTime now, CancellationToken ct)
    {
        var max = Opt.MaxRefreshFamilies;
        if (max <= 0) return;
        var live = await db.RefreshTokens.AsNoTracking()
            .Where(t => t.UserId == userId && t.RevokedAt == null && t.ExpiresAt > now)
            .GroupBy(t => t.FamilyId).Select(g => new { Family = g.Key, Last = g.Max(t => t.CreatedAt) })
            .OrderBy(g => g.Last).ToListAsync(ct);
        var excess = live.Count - (max - 1);
        if (excess <= 0) return;
        var evict = live.Take(excess).Select(g => g.Family).ToList();
        await db.RefreshTokens.Where(t => evict.Contains(t.FamilyId) && t.RevokedAt == null)
            .ExecuteUpdateAsync(s => s.SetProperty(t => t.RevokedAt, now), ct);
    }

    private static bool IsUniqueViolation(DbUpdateException ex) => ex.InnerException switch
    {
        Npgsql.PostgresException pg => pg.SqlState == Npgsql.PostgresErrorCodes.UniqueViolation,
        { } inner when inner.GetType().FullName == "Microsoft.Data.Sqlite.SqliteException" => inner.Message.Contains("UNIQUE constraint failed", StringComparison.Ordinal),
        _ => false,
    };

    /// <summary>Deletes rows that expired, were revoked or were used (rotated) more than the retention period ago.</summary>
    public Task<int> PurgeAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        var cutoff = now.AddDays(-Opt.RefreshPurgeRetentionDays).UtcDateTime;
        return db.RefreshTokens.Where(t => t.ExpiresAt < cutoff || (t.RevokedAt != null && t.RevokedAt < cutoff)
            || (t.UsedAt != null && t.UsedAt < cutoff)).ExecuteDeleteAsync(ct);
    }

    // A pre-ADR-0010 stateless ticket is stored as an unused root row keyed by its hash, then rotated like any token.
    // The unique hash index makes the exchange single-use: a second presentation finds the (now used) row and follows grace/reuse rules,
    // so an old ticket can never be exchanged more than once.
    private async Task<RefreshToken?> AdoptLegacyTicketAsync(string presented, string hash, DateTime now, CancellationToken ct)
    {
        var o = Opt;
        if (!o.LegacyRefreshTickets || (o.LegacyRefreshTicketsUntil is { } until && now >= until.UtcDateTime)) return null;
        var ticket = bearer.Get(IdentityConstants.BearerScheme).RefreshTokenProtector.Unprotect(presented);
        if (ticket?.Properties.ExpiresUtc is not { } expires || expires.UtcDateTime <= now
            || await signIn.ValidateSecurityStampAsync(ticket.Principal) is not { } user
            || !await MaySignInAsync(user))
            return null;
        await EnforceFamilyCapAsync(user.Id, now, ct);
        var row = new RefreshToken
        {
            Id = Guid.NewGuid(), FamilyId = Guid.NewGuid(), UserId = user.Id, TokenHash = hash,
            SecurityStamp = await users.GetSecurityStampAsync(user) ?? string.Empty, CreatedAt = now,
            ExpiresAt = new[] { expires.UtcDateTime, now.AddDays(Opt.RefreshTokenDays) }.Min(),
        };
        try
        {
            db.RefreshTokens.Add(row);
            await db.SaveChangesAsync(ct);
            return row;
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            // A parallel request adopted the same ticket first (unique hash): use its row.
            db.ChangeTracker.Clear();
            return await db.RefreshTokens.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == hash, ct);
        }
    }

    private (RefreshToken Row, string Raw) NewRow(Guid userId, Guid familyId, Guid? parentId, DateTime now, string stamp)
    {
        var raw = WebEncoders.Base64UrlEncode(RandomNumberGenerator.GetBytes(32)); // 256 bits
        return (new RefreshToken
        {
            Id = Guid.NewGuid(), FamilyId = familyId, UserId = userId, TokenHash = Hash(raw), SecurityStamp = stamp, ParentId = parentId,
            CreatedAt = now, ExpiresAt = now.AddDays(Opt.RefreshTokenDays),
        }, raw);
    }

    private static string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    [LoggerMessage(EventId = 20, Level = LogLevel.Information, Message = "Refresh token {TokenId} (family {FamilyId}) replayed within the grace window; sibling issued.")]
    private static partial void GraceReplay(ILogger log, Guid tokenId, Guid familyId);

    [LoggerMessage(EventId = 21, Level = LogLevel.Warning, Message = "Refresh token reuse detected for token {TokenId}; family {FamilyId} of user {UserId} revoked.")]
    private static partial void ReuseDetected(ILogger log, Guid tokenId, Guid familyId, Guid userId);
}
