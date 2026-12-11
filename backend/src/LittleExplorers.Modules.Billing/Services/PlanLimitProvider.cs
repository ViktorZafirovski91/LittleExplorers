using LittleExplorers.SharedKernel;

namespace LittleExplorers.Modules.Billing.Services;

/// <summary>Plan to child-profile limit (ADR-0009 section 4; Premium 1 and Family 4 are the accepted defaults).</summary>
internal static class PlanLimits
{
    public static int MaxProfiles(EntitlementPlan plan) => plan switch
    {
        EntitlementPlan.Family => 4,
        _ => 1, // Free and Premium
    };
}

/// <summary>Profile limit from the family's current entitlement; replaces Identity's configured fallback when Billing has a database.</summary>
internal sealed class PlanLimitProvider(IEntitlementReader entitlements) : IProfileLimitProvider
{
    public async Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default) =>
        PlanLimits.MaxProfiles((await entitlements.GetAsync(familyId, ct)).Plan);
}
