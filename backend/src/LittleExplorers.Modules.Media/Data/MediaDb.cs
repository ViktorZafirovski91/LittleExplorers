using LittleExplorers.Modules.Media.Domain;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Media.Data;

public sealed class MediaDb(DbContextOptions<MediaDb> options) : DbContext(options)
{
    public const string Schema = "media";

    public DbSet<MediaAsset> MediaAssets => Set<MediaAsset>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<MediaAsset>(e =>
        {
            e.ToTable("media_asset");
            e.HasKey(x => x.Id);
            e.Property(x => x.StorageKey).HasMaxLength(128);
            e.Property(x => x.ContentSha256).HasMaxLength(64);
            e.Property(x => x.Format).HasMaxLength(8);
            e.Property(x => x.Author).HasMaxLength(200);
            e.Property(x => x.Licence).HasMaxLength(200);
            e.Property(x => x.Territory).HasMaxLength(200);
            e.Property(x => x.AgreementRef).HasMaxLength(200);
            e.Property(x => x.SourceType).HasMaxLength(16);
            e.Property(x => x.Status).HasMaxLength(16);
            // The hash names the public URL and identical bytes are stored once.
            e.HasIndex(x => x.ContentSha256).IsUnique();
        });
    }
}
