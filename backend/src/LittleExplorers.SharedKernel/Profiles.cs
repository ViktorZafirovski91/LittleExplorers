namespace LittleExplorers.SharedKernel;

/// <summary>What other modules may know about a child profile: its pseudonymous id, age band and learning language. No name, no avatar.</summary>
public sealed record ProfileInfo(Guid ProfileId, string AgeBand, string LearningLanguage);

/// <summary>
/// Lets Learning (and later F05) check that a profile belongs to the caller's family without referencing Identity
/// (ADR-0001, ADR-0007 section 3). Implemented by Identity.
/// </summary>
public interface IProfileDirectory
{
    /// <summary>The profile, or null when it does not exist or belongs to another family (callers answer 404 either way).</summary>
    Task<ProfileInfo?> FindAsync(Guid familyId, Guid profileId, CancellationToken ct = default);
}

/// <summary>
/// Implemented by every module that stores data keyed by profile id. Identity calls all of them before it hard-deletes a
/// profile (profile deletion and the 30-day account purge, ADR-0003), so no child data outlives its profile.
/// </summary>
public interface IProfileDataEraser
{
    /// <summary>Deletes everything held for these profiles. Must be idempotent: a failed purge is retried.</summary>
    Task EraseAsync(IReadOnlyCollection<Guid> profileIds, CancellationToken ct = default);
}

/// <summary>
/// How many child profiles a family may have. Identity asks before creating a profile; Billing answers from the family's
/// entitlement (ADR-0009 section 4). Identity keeps a configured fallback for hosts without Billing.
/// </summary>
public interface IProfileLimitProvider
{
    Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default);
}
