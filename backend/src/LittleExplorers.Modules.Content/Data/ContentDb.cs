using LittleExplorers.Modules.Content.Domain;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Data;

public sealed class ContentDb(DbContextOptions<ContentDb> options) : DbContext(options)
{
    public const string Schema = "content";

    public DbSet<Category> Categories => Set<Category>();
    public DbSet<CategoryTranslation> CategoryTranslations => Set<CategoryTranslation>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuestionTranslation> QuestionTranslations => Set<QuestionTranslation>();
    public DbSet<TranslationRevision> TranslationRevisions => Set<TranslationRevision>();
    public DbSet<SourceReference> SourceReferences => Set<SourceReference>();
    public DbSet<ContentRelease> ContentReleases => Set<ContentRelease>();
    public DbSet<ContentReport> ContentReports => Set<ContentReport>();
    public DbSet<ContentReportEvent> ContentReportEvents => Set<ContentReportEvent>();
    public DbSet<GlossaryTerm> GlossaryTerms => Set<GlossaryTerm>();
    public DbSet<TranslationCheckAck> TranslationCheckAcks => Set<TranslationCheckAck>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        ArgumentNullException.ThrowIfNull(modelBuilder);
        modelBuilder.HasDefaultSchema(Schema);

        modelBuilder.Entity<Category>(e =>
        {
            e.ToTable("category");
            e.HasKey(x => x.Id);
            e.Property(x => x.Slug).HasMaxLength(64);
            e.HasIndex(x => x.Slug).IsUnique();
        });
        modelBuilder.Entity<CategoryTranslation>(e =>
        {
            e.ToTable("category_translation");
            e.HasKey(x => new { x.CategoryId, x.Locale });
            e.Property(x => x.Locale).HasMaxLength(8);
            e.Property(x => x.Name).HasMaxLength(100);
            e.Property(x => x.ImageAlt).HasMaxLength(200);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Question>(e =>
        {
            e.ToTable("question");
            e.HasKey(x => x.Id);
            e.Property(x => x.Tags).HasMaxLength(400);
            e.Property(x => x.AgeBands).HasMaxLength(32);
            e.HasIndex(x => x.CategoryId);
            e.HasOne<Category>().WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<QuestionTranslation>(e =>
        {
            e.ToTable("question_translation");
            e.HasKey(x => x.Id);
            e.Property(x => x.Locale).HasMaxLength(8);
            e.Property(x => x.Title).HasMaxLength(200);
            e.Property(x => x.ShortAnswer).HasMaxLength(500);
            e.Property(x => x.Level5To7).HasMaxLength(2000);
            e.Property(x => x.Level8To10).HasMaxLength(2000);
            e.Property(x => x.Level11To12).HasMaxLength(2000);
            e.Property(x => x.LearningObjective).HasMaxLength(500);
            e.Property(x => x.ImageAlt).HasMaxLength(200);
            e.Property(x => x.ImageCaption).HasMaxLength(300);
            e.Property(x => x.Method).HasMaxLength(16);
            e.Property(x => x.Engine).HasMaxLength(64);
            e.Property(x => x.AuthorName).HasMaxLength(256);
            e.Property(x => x.Status).HasConversion<string>().HasMaxLength(16).IsConcurrencyToken();
            // A concurrent approve/check and edit cannot silently merge: the later writer gets a conflict.
            e.Property(x => x.Revision).IsConcurrencyToken();
            e.HasIndex(x => new { x.QuestionId, x.Locale }).IsUnique();
            e.HasOne<Question>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<GlossaryTerm>(e =>
        {
            e.ToTable("glossary_term");
            e.HasKey(x => x.Id);
            e.Property(x => x.MkTerm).HasMaxLength(100);
            e.Property(x => x.MkTermKey).HasMaxLength(100);
            e.Property(x => x.MatchMode).HasMaxLength(8);
            e.Property(x => x.Note).HasMaxLength(500);
            e.HasIndex(x => x.MkTermKey).IsUnique();
        });
        modelBuilder.Entity<TranslationCheckAck>(e =>
        {
            e.ToTable("translation_check_ack");
            e.HasKey(x => x.Id);
            e.Property(x => x.FindingsFingerprint).HasMaxLength(64);
            e.Property(x => x.ActorName).HasMaxLength(256);
            e.Property(x => x.Note).HasMaxLength(1000);
            // One acknowledgement per revision and exact findings: makes acknowledging idempotent even under a race (the name stays under PostgreSQL's 63 characters).
            e.HasIndex(x => new { x.TranslationId, x.Revision, x.FindingsFingerprint }).IsUnique().HasDatabaseName("UX_translation_check_ack_revision_fingerprint");
            e.HasOne<QuestionTranslation>().WithMany().HasForeignKey(x => x.TranslationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<TranslationRevision>(e =>
        {
            e.ToTable("translation_revision");
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(16);
            e.Property(x => x.ActorName).HasMaxLength(256);
            e.HasIndex(x => new { x.TranslationId, x.Revision });
            e.HasOne<QuestionTranslation>().WithMany().HasForeignKey(x => x.TranslationId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<SourceReference>(e =>
        {
            e.ToTable("source_reference");
            e.HasKey(x => x.Id);
            e.Property(x => x.Citation).HasMaxLength(500);
            e.Property(x => x.Url).HasMaxLength(500);
            e.HasIndex(x => x.QuestionId);
            e.HasOne<Question>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ContentRelease>(e =>
        {
            e.ToTable("content_release");
            e.HasKey(x => x.Id);
            e.Property(x => x.Language).HasMaxLength(8);
            e.Property(x => x.Checksum).HasMaxLength(64);
            e.Property(x => x.Signature).HasMaxLength(128);
            e.Property(x => x.SignatureKeyId).HasMaxLength(32);
            e.Property(x => x.CatalogChecksum).HasMaxLength(64);
            e.Property(x => x.CatalogSignature).HasMaxLength(128);
            e.Property(x => x.CatalogSignatureKeyId).HasMaxLength(32);
            e.Property(x => x.CreatedByName).HasMaxLength(256);
            e.HasIndex(x => new { x.Language, x.Version }).IsUnique();
        });
        modelBuilder.Entity<ContentReport>(e =>
        {
            e.ToTable("content_report");
            e.HasKey(x => x.Id);
            e.Property(x => x.Locale).HasMaxLength(8);
            e.Property(x => x.ReasonCode).HasMaxLength(24);
            e.Property(x => x.Note).HasMaxLength(280);
            // Two editors cannot both close (or triage) the same report: the later writer gets a conflict.
            e.Property(x => x.Status).HasMaxLength(16).IsConcurrencyToken();
            e.Property(x => x.ResolvedByName).HasMaxLength(256);
            e.Property(x => x.ResolutionNote).HasMaxLength(1000);
            e.HasIndex(x => new { x.Status, x.LastReportedAt });
            // Collapse key: at most one open noteless report per (question, locale, reason), also under races.
            e.HasIndex(x => new { x.QuestionId, x.Locale, x.ReasonCode }).IsUnique()
                .HasFilter("\"Status\" = 'open' AND \"Note\" IS NULL");
            e.HasOne<Question>().WithMany().HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<QuestionTranslation>().WithMany().HasForeignKey(x => x.TranslationId).OnDelete(DeleteBehavior.Restrict);
        });
        modelBuilder.Entity<ContentReportEvent>(e =>
        {
            e.ToTable("content_report_event");
            e.HasKey(x => x.Id);
            e.Property(x => x.Action).HasMaxLength(16);
            e.Property(x => x.ActorName).HasMaxLength(256);
            e.Property(x => x.Note).HasMaxLength(1000);
            e.HasIndex(x => x.ReportId);
            e.HasOne<ContentReport>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
        });
    }
}
