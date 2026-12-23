namespace LittleExplorers.Modules.Media.Domain;

public static class MediaSourceTypes
{
    public const string Commissioned = "commissioned";
    public const string Licensed = "licensed";
    public const string AiAssisted = "ai_assisted";
    public const string Placeholder = "placeholder";
    public static readonly IReadOnlyList<string> All = [Commissioned, Licensed, AiAssisted, Placeholder];

    /// <summary>Rights data (author, licence, territory, agreement) is mandatory for these (F02-R6).</summary>
    public static bool NeedsRights(string sourceType) => sourceType is Commissioned or Licensed;
}

public static class MediaStatuses
{
    public const string Active = "active";
    public const string Withdrawn = "withdrawn";
}

/// <summary>One stored image and its rights register entry (ADR-0012, F02-R6). Referenced by other modules by id only (no foreign key).</summary>
public sealed class MediaAsset
{
    public Guid Id { get; set; }
    public string StorageKey { get; set; } = string.Empty;
    /// <summary>SHA-256 (lower-case hex) of the stored bytes, i.e. after metadata was removed. Names the public URL.</summary>
    public string ContentSha256 { get; set; } = string.Empty;
    public int SizeBytes { get; set; }
    public string Format { get; set; } = string.Empty; // png | webp | jpeg
    public int Width { get; set; }
    public int Height { get; set; }
    public string? Author { get; set; }
    public string? Licence { get; set; }
    public string? Territory { get; set; }
    public DateOnly? ExpiresOn { get; set; }
    public string? AgreementRef { get; set; }
    public string SourceType { get; set; } = MediaSourceTypes.Placeholder;
    public string Status { get; set; } = MediaStatuses.Active;
    public Guid CreatedBy { get; set; }
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
