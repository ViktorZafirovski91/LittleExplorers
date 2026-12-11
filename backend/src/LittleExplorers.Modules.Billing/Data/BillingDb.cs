using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LittleExplorers.Modules.Billing.Data;

/// <summary>
/// Billing tables (schema <c>billing</c>, ADR-0009 section 1). No foreign keys to other modules (ADR-0001): <c>FamilyId</c> is a plain id.
/// Column names follow the other modules (EF default). The audit table is append-only: see the PostgreSQL trigger in the initial migration.
/// </summary>
public sealed class BillingDb(DbContextOptions<BillingDb> options) : DbContext(options)
{
    public const string Schema = "billing";

    public DbSet<Entitlement> Entitlements => Set<Entitlement>();
    public DbSet<EntitlementAudit> EntitlementAudits => Set<EntitlementAudit>();

    // Timestamps are UTC DateTime so comparisons run in SQL on PostgreSQL and SQLite alike (SQLite cannot compare DateTimeOffset).
    private static readonly ValueConverter<DateTime, DateTime> Utc =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    private static readonly ValueConverter<DateTime?, DateTime?> UtcOptional =
        new(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    // Text values as in ADR-0009: plan "Premium"|"Family", source and status lower case.
    private static readonly ValueConverter<EntitlementSource, string> SourceText =
        new(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<EntitlementSource>(v, true));
    private static readonly ValueConverter<EntitlementState, string> StatusText =
        new(v => v.ToString().ToLowerInvariant(), v => Enum.Parse<EntitlementState>(v, true));
    private static readonly ValueConverter<EntitlementPlan, string> PlanText =
        new(v => v.ToString(), v => Enum.Parse<EntitlementPlan>(v, false));

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<Entitlement>(e =>
        {
            e.ToTable("entitlement", t =>
            {
                t.HasCheckConstraint("CK_entitlement_plan", "\"Plan\" IN ('Premium', 'Family')");
                t.HasCheckConstraint("CK_entitlement_source", "\"Source\" IN ('web', 'apple', 'google', 'school', 'promo', 'manual')");
                t.HasCheckConstraint("CK_entitlement_status", "\"Status\" IN ('active', 'revoked')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Plan).HasConversion(PlanText).HasMaxLength(16);
            e.Property(x => x.Source).HasConversion(SourceText).HasMaxLength(16);
            e.Property(x => x.Status).HasConversion(StatusText).HasMaxLength(16);
            e.Property(x => x.StartsAt).HasConversion(Utc);
            e.Property(x => x.ExpiresAt).HasConversion(UtcOptional);
            e.Property(x => x.VerifiedAt).HasConversion(UtcOptional);
            e.Property(x => x.CreatedAt).HasConversion(Utc);
            e.Property(x => x.UpdatedAt).HasConversion(Utc);
            e.Property(x => x.ProviderReference).HasMaxLength(200);
            e.Property(x => x.RowVersion).IsConcurrencyToken();
            e.HasIndex(x => x.FamilyId);
            e.HasIndex(x => new { x.Source, x.ProviderReference }).IsUnique().HasFilter("\"ProviderReference\" IS NOT NULL");
        });
        modelBuilder.Entity<EntitlementAudit>(e =>
        {
            e.ToTable("entitlement_audit", t =>
            {
                t.HasCheckConstraint("CK_entitlement_audit_actor_type", "\"ActorType\" IN ('staff', 'system')");
                t.HasCheckConstraint("CK_entitlement_audit_action",
                    "\"Action\" IN ('granted', 'revoked', 'expiry_changed', 'plan_changed', 'status_changed')");
            });
            e.HasKey(x => x.Id);
            e.Property(x => x.OccurredAt).HasConversion(Utc);
            e.Property(x => x.ActorType).HasMaxLength(16);
            e.Property(x => x.Action).HasMaxLength(32);
            e.Property(x => x.Reason).HasMaxLength(500);
            // jsonb on PostgreSQL; plain text elsewhere (SQLite in tests)
            if (Database.IsNpgsql())
            {
                e.Property(x => x.Before).HasColumnType("jsonb");
                e.Property(x => x.After).HasColumnType("jsonb");
            }
            e.HasIndex(x => new { x.FamilyId, x.OccurredAt });
        });
    }
}
