using LittleExplorers.SharedKernel;

namespace LittleExplorers.Modules.Billing.Domain;

/// <summary>Where an entitlement came from. Declaration order is the tie-break order of ADR-0009 section 2.</summary>
public enum EntitlementSource
{
    Web = 0,
    Apple = 1,
    Google = 2,
    School = 3,
    Promo = 4,
    Manual = 5,
}

public enum EntitlementState
{
    Active = 0,
    Revoked = 1,
}

/// <summary>
/// One grant or subscription of a family (ADR-0009 section 1). <see cref="FamilyId"/> is a plain id (no foreign key to Identity).
/// Free is the absence of a row. Timestamps are UTC.
/// </summary>
public sealed class Entitlement
{
    public Guid Id { get; set; }
    public Guid FamilyId { get; set; }
    public EntitlementPlan Plan { get; set; }
    public EntitlementSource Source { get; set; }
    public EntitlementState Status { get; set; }
    public DateTime StartsAt { get; set; }
    /// <summary>Null = no end (provider sources only; staff grants must expire, ADR-0009).</summary>
    public DateTime? ExpiresAt { get; set; }
    /// <summary>Opaque provider id, never shown to clients.</summary>
    public string? ProviderReference { get; set; }
    public DateTime? VerifiedAt { get; set; }
    public bool CancelAtPeriodEnd { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    /// <summary>Optimistic concurrency token, incremented on every change.</summary>
    public int RowVersion { get; set; }
}

/// <summary>
/// Append-only history of entitlement changes (a PostgreSQL trigger rejects UPDATE and DELETE). Holds no child data, emails or IPs;
/// staff are identified by user id only. <see cref="Reason"/> is staff free text: never log it or send it to analytics.
/// </summary>
public sealed class EntitlementAudit
{
    public long Id { get; set; }
    public Guid EntitlementId { get; set; }
    public Guid FamilyId { get; set; }
    public DateTime OccurredAt { get; set; }
    public string ActorType { get; set; } = "";
    public Guid? ActorUserId { get; set; }
    public string Action { get; set; } = "";
    /// <summary>JSON of plan, source, status, startsAt, expiresAt only.</summary>
    public string? Before { get; set; }
    public string? After { get; set; }
    public string? Reason { get; set; }
}

public static class AuditActors
{
    public const string Staff = "staff";
    public const string System = "system";
}

public static class AuditActions
{
    public const string Granted = "granted";
    public const string Revoked = "revoked";
    public const string ExpiryChanged = "expiry_changed";
    public const string PlanChanged = "plan_changed";
    public const string StatusChanged = "status_changed";
}
