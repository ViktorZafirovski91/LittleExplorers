namespace LittleExplorers.Modules.Learning;

/// <summary>Settings under <c>Learning</c>. (<c>Learning:AllPremiumOpen</c> in the same section belongs to the entitlement stub.)</summary>
public sealed class LearningOptions
{
    /// <summary>Raw events older than this are deleted (ADR-0007 open question 8, recommended 13 months; assumption until decided).</summary>
    public int EventRetentionMonths { get; set; } = 13;

    /// <summary>Upper bound of favourites per profile, so storage per child stays bounded.</summary>
    public int MaxFavoritesPerProfile { get; set; } = 500;
}
