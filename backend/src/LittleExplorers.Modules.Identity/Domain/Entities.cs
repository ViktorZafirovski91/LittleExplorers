using Microsoft.AspNetCore.Identity;

namespace LittleExplorers.Modules.Identity.Domain;

/// <summary>The parent/guardian account. Owns child profiles, consents and (later) purchases.</summary>
public sealed class FamilyAccount : IdentityUser<Guid>
{
    public string? PinHash { get; set; }
    public int PinFailedCount { get; set; }
    public DateTimeOffset? PinLockedUntil { get; set; }
    public DateTimeOffset? DeletionRequestedAt { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public enum AgeBand
{
    Age5To7 = 1,
    Age8To10 = 2,
    Age11To12 = 3,
}

/// <summary>Child profile. Stores only a pseudonym, avatar, age band and languages (F01-R4).</summary>
public sealed class ChildProfile
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public string DisplayName { get; set; } = string.Empty;
    public string Avatar { get; set; } = string.Empty;
    public AgeBand AgeBand { get; set; }
    public string AppLanguage { get; set; } = string.Empty;
    public string LearningLanguage { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class ConsentRecord
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public string Type { get; set; } = string.Empty;
    public string PolicyVersion { get; set; } = string.Empty;
    public DateTimeOffset AgreedAt { get; set; }
}
