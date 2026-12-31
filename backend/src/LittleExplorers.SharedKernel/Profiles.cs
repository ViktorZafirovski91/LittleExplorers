namespace LittleExplorers.SharedKernel;

/// <summary>What other modules may know about a child profile: its pseudonymous id, age band and learning language. No name, no avatar.</summary>
public sealed record ProfileInfo(Guid ProfileId, string AgeBand, string LearningLanguage);

/// <summary>
/// Lets Learning (and later F05) check that a profile belongs to the caller's family without referencing Identity
/// (ADR-0001, ADR-0007 section 3). Implemented by Identity.
/// </summary>
public interface IProfileDirectory
{
    /// <summary>The profile, or null when it does not exist or belongs to another family (callers answer 404 either way).</summary>
    Task<ProfileInfo?> FindAsync(Guid familyId, Guid profileId, CancellationToken ct = default);
}

/// <summary>
/// Implemented by every module that stores data keyed by profile id. Identity calls all of them before it hard-deletes a
/// profile (profile deletion and the 30-day account purge, ADR-0003), so no child data outlives its profile.
/// </summary>
public interface IProfileDataEraser
{
    /// <summary>Deletes everything held for these profiles. Must be idempotent: a failed purge is retried.</summary>
    Task EraseAsync(IReadOnlyCollection<Guid> profileIds, CancellationToken ct = default);
}

/// <summary>One question's progress for one profile, as exported to the parent. Ids and timestamps only (no titles, no free text).</summary>
public sealed record ExportedProgress(
    Guid QuestionId, DateTime? FirstOpenedAt, DateTime? LastOpenedAt, int OpenCount, DateTime? MeaningfullyViewedAt,
    int? BestCorrect, int? LatestCorrect, DateTime? LatestQuizAt, int? QuizTotal, int QuizAttempts);

/// <summary>A favourite question of a profile.</summary>
public sealed record ExportedFavorite(Guid QuestionId, DateTime AddedAt);

/// <summary>One raw learning event of a profile (type, question id, language code, timestamp, small numbers).</summary>
public sealed record ExportedEvent(
    string Type, Guid QuestionId, string Language, DateTime OccurredAt, Guid? FromQuestionId, int? Correct, int? Total, bool? MeaningfullyViewed);

/// <summary>
/// Everything one module holds for one profile that the family generated. Each list is capped by the exporting module
/// (newest first); the per-list flags say which list was cut and <see cref="Truncated"/> is their OR (kept for compatibility).
/// </summary>
public sealed record ProfileLearningExport(
    IReadOnlyList<ExportedProgress> Progress, IReadOnlyList<ExportedFavorite> Favorites, IReadOnlyList<ExportedEvent> Events,
    bool ProgressTruncated, bool FavoritesTruncated, bool EventsTruncated)
{
    /// <summary>True when any list was cut.</summary>
    public bool Truncated => ProgressTruncated || FavoritesTruncated || EventsTruncated;

    public static ProfileLearningExport Empty { get; } = new([], [], [], false, false, false);
}

/// <summary>
/// Implemented by the module that stores learning data keyed by profile id (Learning). Identity calls it for the family's
/// own profile ids when the parent exports the family's data (F01-R6, access right), so the export covers what
/// <see cref="IProfileDataEraser"/> deletes. The caller passes only ids it has already verified belong to the family.
/// </summary>
public interface IProfileDataExporter
{
    /// <summary>One entry per requested profile id (an empty export when nothing is stored). Read-only.</summary>
    Task<IReadOnlyDictionary<Guid, ProfileLearningExport>> ExportAsync(IReadOnlyCollection<Guid> profileIds, CancellationToken ct = default);
}

/// <summary>
/// How many child profiles a family may have. Identity asks before creating a profile; Billing answers from the family's
/// entitlement (ADR-0009 section 4). Identity keeps a configured fallback for hosts without Billing.
/// </summary>
public interface IProfileLimitProvider
{
    Task<int> GetLimitAsync(Guid familyId, CancellationToken ct = default);
}
