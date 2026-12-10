namespace LittleExplorers.Modules.Content.Domain;

public enum TranslationStatus
{
    MachineDraft = 1,
    FounderChecked = 2,
    Approved = 3,
}

public static class TranslationMethods
{
    public const string Original = "original";
    public const string Machine = "machine";
    public const string MachineEdited = "machine_edited";
    public static readonly IReadOnlyList<string> All = [Original, Machine, MachineEdited];
}

public sealed class Category
{
    public Guid Id { get; set; }
    public string Slug { get; set; } = string.Empty;
    public int SortOrder { get; set; }
}

/// <summary>Category names are managed by Reviewers/Admins and stored as approved (ADR-0004 note).</summary>
public sealed class CategoryTranslation
{
    public Guid CategoryId { get; set; }
    public string Locale { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
}

/// <summary>Language-neutral part of a question (F02-R1/R2).</summary>
public sealed class Question
{
    public Guid Id { get; set; }
    public Guid CategoryId { get; set; }
    public string Tags { get; set; } = string.Empty;      // comma separated
    public string AgeBands { get; set; } = string.Empty;  // comma separated, e.g. "5-7,8-10"
    public bool IsFree { get; set; }
    public bool Archived { get; set; }
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
}

public sealed class QuestionTranslation
{
    public Guid Id { get; set; }
    public Guid QuestionId { get; set; }
    public string Locale { get; set; } = string.Empty;
    public string Title { get; set; } = string.Empty;
    public string ShortAnswer { get; set; } = string.Empty;
    public string Level5To7 { get; set; } = string.Empty;
    public string Level8To10 { get; set; } = string.Empty;
    public string Level11To12 { get; set; } = string.Empty;
    public string LearningObjective { get; set; } = string.Empty;
    public string QuizJson { get; set; } = "[]";
    public string Method { get; set; } = TranslationMethods.Original;
    public string? Engine { get; set; }
    public TranslationStatus Status { get; set; }
    public int Revision { get; set; }
    public Guid AuthorId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public Guid? CheckedById { get; set; }
    public DateTimeOffset? CheckedAt { get; set; }
    public Guid? ApprovedById { get; set; }
    public DateTimeOffset? ApprovedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}

/// <summary>Append-only history: a snapshot after every edit and every status change (F02-R5).</summary>
public sealed class TranslationRevision
{
    public Guid Id { get; set; }
    public Guid TranslationId { get; set; }
    public int Revision { get; set; }
    public string Action { get; set; } = string.Empty; // created | edited | checked | approved | self_approved | archived | restored | (reset reasons)
    public string SnapshotJson { get; set; } = string.Empty;
    public Guid ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public DateTimeOffset At { get; set; }
}

public sealed class SourceReference
{
    public Guid Id { get; set; }
    public Guid QuestionId { get; set; }
    public string Citation { get; set; } = string.Empty;
    public string? Url { get; set; }
    public DateOnly DateChecked { get; set; }
}

/// <summary>Immutable published release for one language (F02-R7).</summary>
public sealed class ContentRelease
{
    public Guid Id { get; set; }
    public string Language { get; set; } = string.Empty;
    public int Version { get; set; }
    public string PayloadJson { get; set; } = string.Empty;
    public string Checksum { get; set; } = string.Empty;
    /// <summary>ES256 signature (Base64) over the UTF-8 payload bytes; null for releases published before signing or without a key.</summary>
    public string? Signature { get; set; }
    public string? SignatureKeyId { get; set; }
    /// <summary>
    /// Public view of the release (ADR-0007 section 2): the same document, but every premium question is reduced to id, category,
    /// tags, age bands, <c>isFree=false</c> and title. This is what anonymous clients get; <see cref="PayloadJson"/> needs an entitlement.
    /// Null only for releases published before the split; filled on first read (<c>ReleaseCatalog.EnsureAsync</c>).
    /// </summary>
    public string? CatalogJson { get; set; }
    public string? CatalogChecksum { get; set; }
    public string? CatalogSignature { get; set; }
    public string? CatalogSignatureKeyId { get; set; }
    public Guid CreatedBy { get; set; }
    public string CreatedByName { get; set; } = string.Empty;
    public DateTimeOffset CreatedAt { get; set; }
}

public static class ReportReasons
{
    public const string Inappropriate = "inappropriate";
    public static readonly IReadOnlyList<string> All = ["wrong_fact", "unclear", "typo_translation", "quiz_wrong", Inappropriate, "other"];
}

public static class ReportStatus
{
    public const string Open = "open";
    public const string Triaged = "triaged";
    public const string Resolved = "resolved";
    public const string Rejected = "rejected";
    public static readonly IReadOnlyList<string> All = [Open, Triaged, Resolved, Rejected];
}

/// <summary>
/// A reader's error report on one translation (F02-R8, ADR-0005). Deliberately has no reporter identity,
/// device or IP: the only free text is the optional <see cref="Note"/>, which needs a signed-in parent.
/// </summary>
public sealed class ContentReport
{
    public Guid Id { get; set; }
    public Guid QuestionId { get; set; }
    public string Locale { get; set; } = string.Empty;
    public Guid TranslationId { get; set; }
    public int RevisionAtReport { get; set; }
    public string ReasonCode { get; set; } = string.Empty;
    public string? Note { get; set; }
    public int ReportCount { get; set; } = 1;
    public string Status { get; set; } = ReportStatus.Open;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset LastReportedAt { get; set; }
    public Guid? TriagedBy { get; set; }
    public DateTimeOffset? TriagedAt { get; set; }
    /// <summary>Staff member who closed the report (resolved or rejected).</summary>
    public Guid? ResolvedBy { get; set; }
    public string? ResolvedByName { get; set; }
    public DateTimeOffset? ResolvedAt { get; set; }
    public string? ResolutionNote { get; set; }
    public int? ResolutionRevision { get; set; }
}

/// <summary>Append-only triage history of a report (staff actions only).</summary>
public sealed class ContentReportEvent
{
    public Guid Id { get; set; }
    public Guid ReportId { get; set; }
    public string Action { get; set; } = string.Empty; // triaged | resolved | rejected
    public Guid ActorId { get; set; }
    public string ActorName { get; set; } = string.Empty;
    public string? Note { get; set; }
    public DateTimeOffset At { get; set; }
}
