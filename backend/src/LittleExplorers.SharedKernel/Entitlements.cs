using Microsoft.Extensions.Configuration;

namespace LittleExplorers.SharedKernel;

/// <summary>
/// Lets modules ask whether a family may open premium content, without referencing Billing (ADR-0001, ADR-0007 section 2).
/// F06 (subscriptions) replaces the default implementation; no caller changes.
/// </summary>
public interface IEntitlementReader
{
    Task<bool> HasPremiumAsync(Guid familyId, CancellationToken ct = default);

    /// <summary>What the family may access right now (ADR-0009 section 4). No row means <see cref="EffectiveEntitlement.Free"/>.</summary>
    Task<EffectiveEntitlement> GetAsync(Guid familyId, CancellationToken ct = default);
}

/// <summary>Plans in ascending order of power (the resolver relies on the order). Free is the absence of a row.</summary>
public enum EntitlementPlan
{
    Free = 0,
    Premium = 1,
    Family = 2,
}

/// <summary>
/// The resolved entitlement of one family. <paramref name="Status"/> is <see cref="StatusActive"/> or <see cref="StatusNone"/>;
/// <paramref name="Source"/> is the lower-case source name of the winning row (null for Free). No provider internals.
/// </summary>
public sealed record EffectiveEntitlement(EntitlementPlan Plan, string Status, DateTimeOffset? ExpiresAt, string? Source, bool CancelAtPeriodEnd)
{
    public const string StatusActive = "active";
    public const string StatusNone = "none";

    public static EffectiveEntitlement Free { get; } = new(EntitlementPlan.Free, StatusNone, null, null, false);

    public bool IsPremium => Plan >= EntitlementPlan.Premium;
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

    public async Task<EffectiveEntitlement> GetAsync(Guid familyId, CancellationToken ct = default) =>
        await HasPremiumAsync(familyId, ct)
            ? new EffectiveEntitlement(EntitlementPlan.Premium, EffectiveEntitlement.StatusActive, null, null, false)
            : EffectiveEntitlement.Free;
}
