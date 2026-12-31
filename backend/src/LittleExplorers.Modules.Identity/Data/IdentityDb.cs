using LittleExplorers.Modules.Identity.Domain;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Identity.Data;

public sealed class IdentityDb(DbContextOptions<IdentityDb> options)
    : IdentityDbContext<FamilyAccount, IdentityRole<Guid>, Guid>(options)
{
    public const string Schema = "identity";

    public DbSet<ChildProfile> ChildProfiles => Set<ChildProfile>();
    public DbSet<ConsentRecord> ConsentRecords => Set<ConsentRecord>();
    public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        ArgumentNullException.ThrowIfNull(builder);
        base.OnModelCreating(builder);
        builder.HasDefaultSchema(Schema);
        builder.Entity<FamilyAccount>().ToTable("family_account");
        builder.Entity<ChildProfile>(e =>
        {
            e.ToTable("child_profile");
            e.HasKey(x => x.Id);
            e.Property(x => x.DisplayName).HasMaxLength(Limits.DisplayNameMax);
            e.Property(x => x.Avatar).HasMaxLength(Limits.AvatarMax);
            e.Property(x => x.AppLanguage).HasMaxLength(8);
            e.Property(x => x.LearningLanguage).HasMaxLength(8);
            e.HasIndex(x => x.FamilyId);
            e.HasOne<FamilyAccount>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<ConsentRecord>(e =>
        {
            e.ToTable("consent_record");
            e.HasKey(x => x.Id);
            e.Property(x => x.Type).HasMaxLength(64);
            e.Property(x => x.PolicyVersion).HasMaxLength(32);
            e.HasIndex(x => x.FamilyId);
            e.HasOne<FamilyAccount>().WithMany().HasForeignKey(x => x.FamilyId).OnDelete(DeleteBehavior.Cascade);
        });
        builder.Entity<RefreshToken>(e =>
        {
            e.ToTable("refresh_token");
            e.HasKey(x => x.Id);
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.SecurityStamp).HasMaxLength(256);
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.HasIndex(x => x.UserId);
            e.HasIndex(x => x.FamilyId);
            // Always UTC on the way out (SQLite returns Unspecified), so comparisons and serialisation never shift.
            e.Property(x => x.CreatedAt).HasConversion(Utc, FromUtc);
            e.Property(x => x.ExpiresAt).HasConversion(Utc, FromUtc);
            e.Property(x => x.UsedAt).HasConversion(NullableUtc, NullableFromUtc);
            e.Property(x => x.GraceReplayedAt).HasConversion(NullableUtc, NullableFromUtc);
            e.Property(x => x.RevokedAt).HasConversion(NullableUtc, NullableFromUtc);
            e.HasOne<FamilyAccount>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
    }

    private static readonly System.Linq.Expressions.Expression<Func<DateTime, DateTime>> Utc = v => v;
    private static readonly System.Linq.Expressions.Expression<Func<DateTime, DateTime>> FromUtc = v => DateTime.SpecifyKind(v, DateTimeKind.Utc);
    private static readonly System.Linq.Expressions.Expression<Func<DateTime?, DateTime?>> NullableUtc = v => v;
    private static readonly System.Linq.Expressions.Expression<Func<DateTime?, DateTime?>> NullableFromUtc =
        v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v;
}

public static class Limits
{
    public const int DisplayNameMax = 20;
    public const int AvatarMax = 32;
}
