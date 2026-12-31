namespace LittleExplorers.Modules.Learning;

/// <summary>Settings under <c>Learning</c>. (<c>Learning:AllPremiumOpen</c> in the same section belongs to the entitlement stub.)</summary>
public sealed class LearningOptions
{
    /// <summary>Raw events older than this are deleted (ADR-0007 open question 8, recommended 13 months; assumption until decided).</summary>
    public int EventRetentionMonths { get; set; } = 13;

    /// <summary>Upper bound of favourites per profile, so storage per child stays bounded.</summary>
    public int MaxFavoritesPerProfile { get; set; } = 500;

    /// <summary>Most rows of each list (progress, favourites, events) per profile in the family export; newest first. Beyond it the export says which list was cut (<c>ProgressTruncated</c>, <c>FavoritesTruncated</c>, <c>EventsTruncated</c>; <c>Truncated</c> is their OR).</summary>
    public int ExportMaxRowsPerList { get; set; } = 5000;

    /// <summary>Requests per minute and client address on the learning endpoints (in memory, nothing stored). Default 300: a school or mobile carrier can put many families behind one address.</summary>
    public int RequestsPerMinute { get; set; } = 300;
}
