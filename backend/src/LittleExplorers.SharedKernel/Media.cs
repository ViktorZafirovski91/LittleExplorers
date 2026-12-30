namespace LittleExplorers.SharedKernel;

/// <summary>What a release needs to know about one image asset (ADR-0012). No storage details, no rights text.</summary>
public sealed record MediaAssetInfo(Guid Id, string Hash, int Width, int Height, string SourceType, string Status, DateOnly? ExpiresOn)
{
    public bool IsActive => Status == "active";

    /// <summary>Placeholder and AI-assisted art is for development and mock-ups only (ADR-0012), never for a production release.</summary>
    public bool IsNotForProduction => SourceType is "placeholder" or "ai_assisted";
}

/// <summary>
/// Lets the Content module look up image assets without referencing the Media module (ADR-0001, ADR-0012). The Media module implements it.
/// </summary>
public interface IMediaAssetCatalog
{
    /// <summary>The assets that exist among <paramref name="ids"/>, keyed by id. Unknown ids are simply absent.</summary>
    Task<IReadOnlyDictionary<Guid, MediaAssetInfo>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default);
}

/// <summary>Who may be served an image (ADR-0012 "no premium image is shown or served to a user without entitlement").</summary>
public enum MediaVisibility
{
    /// <summary>Attached to nothing: not served to anyone through the public fetch endpoint.</summary>
    Unused = 0,
    /// <summary>Used by a category or a free question.</summary>
    Public = 1,
    /// <summary>Used only by premium questions: needs an entitlement.</summary>
    PremiumOnly = 2,
}

/// <summary>Lets the Media module ask how an asset is used, without referencing the Content module. The Content module implements it.</summary>
public interface IMediaUsageReader
{
    Task<MediaVisibility> GetVisibilityAsync(Guid mediaId, CancellationToken ct = default);
}
