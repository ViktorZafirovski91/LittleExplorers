using Microsoft.Extensions.Configuration;

namespace LittleExplorers.SharedKernel;

/// <summary>
/// Lets modules ask whether a family may open premium content, without referencing Billing (ADR-0001, ADR-0007 section 2).
/// F06 (subscriptions) replaces the default implementation; no caller changes.
/// </summary>
public interface IEntitlementReader
{
    Task<bool> HasPremiumAsync(Guid familyId, CancellationToken ct = default);
}

/// <summary>
/// Stand-in until F06 exists, so the premium gate can be built and tested now. Nobody is premium unless configured:
/// <c>Learning:AllPremiumOpen=true</c> opens everything (local development only) and
/// <c>Entitlements:Stub:PremiumFamilyIds</c> lists family ids that count as premium (tests, manual checks).
/// There is no payment provider behind this and it must not be used to sell anything.
/// </summary>
public sealed class StubEntitlementReader(IConfiguration config) : IEntitlementReader
{
    public Task<bool> HasPremiumAsync(Guid familyId, CancellationToken ct = default)
    {
        if (config.GetValue<bool>("Learning:AllPremiumOpen")) return Task.FromResult(true);
        var ids = config.GetSection("Entitlements:Stub:PremiumFamilyIds").Get<string[]>() ?? [];
        return Task.FromResult(ids.Any(i => Guid.TryParse(i, out var id) && id == familyId));
    }
}
