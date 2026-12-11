using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Billing.Services;

/// <summary>
/// Answers "what can this family access?" (F06-R1) for every module through <see cref="IEntitlementReader"/>. No cross-request
/// cache (ADR-0009 section 6): one indexed query by family, resolved in memory, memoised for the lifetime of the request scope.
/// </summary>
internal sealed class EntitlementService(BillingDb db, TimeProvider time) : IEntitlementReader
{
    private readonly Dictionary<Guid, EffectiveEntitlement> _memo = [];

    public async Task<bool> HasPremiumAsync(Guid familyId, CancellationToken ct = default) =>
        (await GetAsync(familyId, ct)).IsPremium;

    public async Task<EffectiveEntitlement> GetAsync(Guid familyId, CancellationToken ct = default)
    {
        if (_memo.TryGetValue(familyId, out var known)) return known;
        var rows = await db.Entitlements.AsNoTracking().Where(e => e.FamilyId == familyId).ToListAsync(ct);
        var resolved = EntitlementResolver.Resolve(rows, time.GetUtcNow().UtcDateTime);
        _memo[familyId] = resolved;
        return resolved;
    }
}
