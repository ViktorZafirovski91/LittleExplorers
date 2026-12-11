using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.SharedKernel;

namespace LittleExplorers.Modules.Billing.Services;

/// <summary>
/// The single precedence rule of ADR-0009 section 2, pure and table-tested. A row is effective iff it is active, has started
/// and has not expired (<c>now &lt; ExpiresAt</c>). The highest plan wins; ties go to the later expiry (no end is latest), then to
/// the source order web, apple, google, school, promo, manual. No effective row means Free.
/// </summary>
public static class EntitlementResolver
{
    public static bool IsEffective(Entitlement row, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(row);
        return row.Status == EntitlementState.Active
            && row.StartsAt <= nowUtc
            && (row.ExpiresAt is null || nowUtc < row.ExpiresAt);
    }

    /// <summary>The winning row, or null when the family is Free. Rows of several families are not mixed up: pass one family's rows.</summary>
    public static Entitlement? Winner(IEnumerable<Entitlement> rows, DateTime nowUtc)
    {
        ArgumentNullException.ThrowIfNull(rows);
        return rows
            .Where(r => IsEffective(r, nowUtc))
            .OrderByDescending(r => r.Plan)
            .ThenByDescending(r => r.ExpiresAt is null ? DateTime.MaxValue : r.ExpiresAt.Value)
            .ThenBy(r => r.Source)
            .ThenBy(r => r.Id) // deterministic when everything else is equal
            .FirstOrDefault();
    }

    public static EffectiveEntitlement Resolve(IEnumerable<Entitlement> rows, DateTime nowUtc)
    {
        var winner = Winner(rows, nowUtc);
        if (winner is null) return EffectiveEntitlement.Free;
        DateTimeOffset? expires = winner.ExpiresAt is { } e ? new DateTimeOffset(DateTime.SpecifyKind(e, DateTimeKind.Utc)) : null;
        return new EffectiveEntitlement(winner.Plan, EffectiveEntitlement.StatusActive, expires, winner.Source.ToString().ToLowerInvariant(), winner.CancelAtPeriodEnd);
    }
}
