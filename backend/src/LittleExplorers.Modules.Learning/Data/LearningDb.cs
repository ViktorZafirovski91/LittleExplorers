using LittleExplorers.Modules.Learning.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;

namespace LittleExplorers.Modules.Learning.Data;

/// <summary>
/// Learning tables (schema <c>learning</c>). No foreign keys to Identity or Content (separate modules, ADR-0001):
/// rows are keyed by the pseudonymous profile id and the language-neutral question id.
/// </summary>
public sealed class LearningDb(DbContextOptions<LearningDb> options) : DbContext(options)
{
    public const string Schema = "learning";

    public DbSet<ProgressEvent> ProgressEvents => Set<ProgressEvent>();
    public DbSet<QuestionProgress> QuestionProgress => Set<QuestionProgress>();
    public DbSet<Favorite> Favorites => Set<Favorite>();

    // Timestamps are UTC DateTime so comparisons run in SQL on PostgreSQL and SQLite alike (SQLite cannot compare DateTimeOffset).
    private static readonly ValueConverter<DateTime, DateTime> Utc =
        new(v => v, v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
    private static readonly ValueConverter<DateTime?, DateTime?> UtcOptional =
        new(v => v, v => v.HasValue ? DateTime.SpecifyKind(v.Value, DateTimeKind.Utc) : v);

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);
        modelBuilder.Entity<ProgressEvent>(e =>
        {
            e.ToTable("progress_event");
            e.HasKey(x => new { x.ProfileId, x.Id });
            e.Property(x => x.ProfileId).ValueGeneratedNever();
            e.Property(x => x.Id).ValueGeneratedNever();
            e.Property(x => x.Type).HasMaxLength(32);
            e.Property(x => x.Language).HasMaxLength(8);
            e.Property(x => x.OccurredAt).HasConversion(Utc);
            e.Property(x => x.ReceivedAt).HasConversion(Utc);
            e.HasIndex(x => x.ReceivedAt);
        });
        modelBuilder.Entity<QuestionProgress>(e =>
        {
            e.ToTable("question_progress");
            e.HasKey(x => new { x.ProfileId, x.QuestionId });
            e.Property(x => x.ProfileId).ValueGeneratedNever();
            e.Property(x => x.QuestionId).ValueGeneratedNever();
            e.Property(x => x.FirstOpenedAt).HasConversion(UtcOptional);
            e.Property(x => x.LastOpenedAt).HasConversion(UtcOptional);
            e.Property(x => x.MeaningfullyViewedAt).HasConversion(UtcOptional);
            e.Property(x => x.LatestQuizAt).HasConversion(UtcOptional);
            e.Property(x => x.Version).IsConcurrencyToken();
        });
        modelBuilder.Entity<Favorite>(e =>
        {
            e.ToTable("favorite");
            e.HasKey(x => new { x.ProfileId, x.QuestionId });
            e.Property(x => x.ProfileId).ValueGeneratedNever();
            e.Property(x => x.QuestionId).ValueGeneratedNever();
            e.Property(x => x.AddedAt).HasConversion(Utc);
        });
    }
}
