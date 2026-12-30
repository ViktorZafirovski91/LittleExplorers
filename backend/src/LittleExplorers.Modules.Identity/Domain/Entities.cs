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

/// <summary>
/// One refresh token of a sign-in family (ADR-0010). Only the SHA-256 of the opaque token is stored. A token is used once;
/// <see cref="SecurityStamp"/> is the account stamp at issue time, so any stamp change invalidates the token.
/// Timestamps are UTC <see cref="DateTime"/> so the single-use UPDATE can compare them in SQL on PostgreSQL and SQLite.
/// </summary>
public sealed class RefreshToken
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public Guid UserId { get; set; }
    public string TokenHash { get; set; } = string.Empty;
    public string SecurityStamp { get; set; } = string.Empty;
    public Guid? ParentId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? UsedAt { get; set; }
    /// <summary>Set once when the single allowed grace replay of a just-used token was answered with a sibling successor.</summary>
    public DateTime? GraceReplayedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
}
