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
    }
}

public static class Limits
{
    public const int DisplayNameMax = 20;
    public const int AvatarMax = 32;
}
