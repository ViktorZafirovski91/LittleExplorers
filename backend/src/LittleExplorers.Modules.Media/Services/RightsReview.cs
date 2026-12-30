using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Media.Domain;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Media.Services;

public sealed record RightsReviewItem(
    Guid Id, string Hash, string SourceType, string? Author, string? Licence, string? Territory, DateOnly? ExpiresOn, string? AgreementRef,
    int? DaysLeft, string Flag, IReadOnlyList<string> MissingFields);

public sealed record RightsReviewResult(DateOnly Today, int WithinDays, bool Truncated, IReadOnlyList<RightsReviewItem> Items);

/// <summary>
/// Read-only rights/expiry review of the media register (F02-R6, ADR-0012). Lists active assets that are already past their expiry
/// (<c>expired</c>), expire within the window (<c>expiring_soon</c>), or are commissioned/licensed without the required rights fields
/// (<c>incomplete_rights</c>). Withdrawn assets are excluded. Does not change any publish rule.
/// </summary>
public sealed class RightsReview(MediaDb db, TimeProvider clock)
{
    public const int DefaultWindowDays = 60;
    public const int MaxWindowDays = 365;
    public const int Cap = 500;
    public const string Expired = "expired";
    public const string ExpiringSoon = "expiring_soon";
    public const string IncompleteRights = "incomplete_rights";

    public async Task<RightsReviewResult> RunAsync(int withinDays, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(clock.GetUtcNow().UtcDateTime);
        var limit = today.AddDays(withinDays);
        var needsRights = new[] { MediaSourceTypes.Commissioned, MediaSourceTypes.Licensed };
        // Expiring/expired first (by date), then assets with no expiry date but incomplete rights.
        var rows = await db.MediaAssets.AsNoTracking()
            .Where(a => a.Status == MediaStatuses.Active
                && ((a.ExpiresOn != null && a.ExpiresOn <= limit)
                    || (needsRights.Contains(a.SourceType)
                        && (string.IsNullOrWhiteSpace(a.Author) || string.IsNullOrWhiteSpace(a.Licence)
                            || string.IsNullOrWhiteSpace(a.Territory) || string.IsNullOrWhiteSpace(a.AgreementRef)))))
            .OrderBy(a => a.ExpiresOn == null).ThenBy(a => a.ExpiresOn).ThenBy(a => a.Id)
            .Take(Cap + 1)
            .ToListAsync(ct);
        var truncated = rows.Count > Cap;
        var items = rows.Take(Cap).Select(a => ToItem(a, today, withinDays)).ToList();
        return new RightsReviewResult(today, withinDays, truncated, items);
    }

    private static RightsReviewItem ToItem(MediaAsset a, DateOnly today, int withinDays)
    {
        var missing = new List<string>();
        if (MediaSourceTypes.NeedsRights(a.SourceType))
        {
            if (string.IsNullOrWhiteSpace(a.Author)) missing.Add("author");
            if (string.IsNullOrWhiteSpace(a.Licence)) missing.Add("licence");
            if (string.IsNullOrWhiteSpace(a.Territory)) missing.Add("territory");
            if (string.IsNullOrWhiteSpace(a.AgreementRef)) missing.Add("agreementRef");
        }
        int? daysLeft = a.ExpiresOn is { } e ? e.DayNumber - today.DayNumber : null;
        // Date flags win only when the date matters: expired, or expiry set and inside the window. Anything else listed is a rights gap.
        // missingFields is filled for every item whatever the flag.
        var flag = daysLeft is < 0 ? Expired : daysLeft is { } d && d <= withinDays ? ExpiringSoon : IncompleteRights;
        return new RightsReviewItem(a.Id, a.ContentSha256, a.SourceType, a.Author, a.Licence, a.Territory, a.ExpiresOn, a.AgreementRef, daysLeft, flag, missing);
    }
}
