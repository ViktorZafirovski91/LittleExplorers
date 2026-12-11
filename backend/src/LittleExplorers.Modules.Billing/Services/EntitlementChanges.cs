using System.Text.Json;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Billing.Services;

/// <summary>Who made a change. Staff are identified by user id only; providers and jobs act as <see cref="AuditActors.System"/>.</summary>
internal sealed record Actor(string Type, Guid? UserId)
{
    public static Actor System { get; } = new(AuditActors.System, null);
    public static Actor Staff(Guid userId) => new(AuditActors.Staff, userId);
}

/// <summary>
/// The only writer of entitlement rows (ADR-0009 section 3). Each change saves the row and exactly one audit row in one
/// <c>SaveChanges</c> (one database transaction): both or neither. A call that changes nothing writes nothing.
/// Callers (grant endpoints in S3, provider adapters later) validate input; this class guards only what the audit needs.
/// </summary>
internal sealed class EntitlementChanges(BillingDb db, TimeProvider time)
{
    public const int MaxReasonLength = 500;

    public async Task<Entitlement> GrantAsync(
        Guid familyId, EntitlementPlan plan, EntitlementSource source, DateTime? expiresAt, Actor actor,
        string? reason = null, DateTime? startsAt = null, string? providerReference = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        if (plan == EntitlementPlan.Free) throw new ArgumentException("Free is the absence of a row and is never stored.", nameof(plan));
        var cleanReason = CleanReason(actor, reason);
        var now = Now();
        var row = new Entitlement
        {
            Id = Guid.NewGuid(), FamilyId = familyId, Plan = plan, Source = source, Status = EntitlementState.Active,
            StartsAt = Utc(startsAt) ?? now, ExpiresAt = Utc(expiresAt), ProviderReference = providerReference,
            CreatedAt = now, UpdatedAt = now,
        };
        db.Entitlements.Add(row);
        db.EntitlementAudits.Add(Audit(row, actor, AuditActions.Granted, null, Snapshot(row), cleanReason, now));
        await db.SaveChangesAsync(ct);
        return row;
    }

    /// <summary>Revokes an active row. Returns false (and writes nothing) when the row is missing or already revoked.</summary>
    public async Task<bool> RevokeAsync(Guid entitlementId, Actor actor, string? reason = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var cleanReason = CleanReason(actor, reason);
        var row = await db.Entitlements.SingleOrDefaultAsync(e => e.Id == entitlementId, ct);
        if (row is null || row.Status == EntitlementState.Revoked) return false;
        var now = Now();
        var before = Snapshot(row);
        row.Status = EntitlementState.Revoked;
        Touch(row, now);
        db.EntitlementAudits.Add(Audit(row, actor, AuditActions.Revoked, before, Snapshot(row), cleanReason, now));
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Changes the end date (null = no end). Returns false (and writes nothing) when the row is missing or the value is unchanged.</summary>
    public async Task<bool> SetExpiryAsync(Guid entitlementId, DateTime? expiresAt, Actor actor, string? reason = null, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(actor);
        var cleanReason = CleanReason(actor, reason);
        var row = await db.Entitlements.SingleOrDefaultAsync(e => e.Id == entitlementId, ct);
        var target = Utc(expiresAt);
        if (row is null || row.ExpiresAt == target) return false;
        var now = Now();
        var before = Snapshot(row);
        row.ExpiresAt = target;
        Touch(row, now);
        db.EntitlementAudits.Add(Audit(row, actor, AuditActions.ExpiryChanged, before, Snapshot(row), cleanReason, now));
        await db.SaveChangesAsync(ct);
        return true;
    }

    private DateTime Now() => time.GetUtcNow().UtcDateTime;

    private static DateTime? Utc(DateTime? value) => value is { } v ? v.Kind == DateTimeKind.Utc ? v : v.ToUniversalTime() : null;

    private static void Touch(Entitlement row, DateTime now)
    {
        row.UpdatedAt = now;
        row.RowVersion++;
    }

    /// <summary>Staff must give a reason (trimmed, non-empty, at most 500 characters); the system may omit it.</summary>
    private static string? CleanReason(Actor actor, string? reason)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            if (actor.Type == AuditActors.Staff) throw new ArgumentException("A staff change needs a reason.", nameof(reason));
            return null;
        }
        if (trimmed.Length > MaxReasonLength) throw new ArgumentException($"The reason is longer than {MaxReasonLength} characters.", nameof(reason));
        return trimmed;
    }

    private static EntitlementAudit Audit(Entitlement row, Actor actor, string action, string? before, string after, string? reason, DateTime now) => new()
    {
        EntitlementId = row.Id, FamilyId = row.FamilyId, OccurredAt = now, ActorType = actor.Type, ActorUserId = actor.UserId,
        Action = action, Before = before, After = after, Reason = reason,
    };

    /// <summary>Plan, source, status, start and end only; never provider references or payloads.</summary>
    private static string Snapshot(Entitlement row) => JsonSerializer.Serialize(new
    {
        plan = row.Plan.ToString().ToLowerInvariant(),
        source = row.Source.ToString().ToLowerInvariant(),
        status = row.Status.ToString().ToLowerInvariant(),
        startsAt = row.StartsAt,
        expiresAt = row.ExpiresAt,
    });
}
