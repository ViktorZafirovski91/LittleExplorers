using System.Text.Json;
using LittleExplorers.Modules.Content.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>
/// Tells the Media module who may be served an image (ADR-0012, ADR-0007). Visibility follows the <b>latest published release of
/// each language</b>, not the draft: an image attached in the CMS but not yet published, or dropped from the latest release, is not
/// served (<see cref="MediaVisibility.Unused"/>). An image that the latest release uses as a category cover or on a free question
/// is public; one used only on premium questions is premium-only. When an image is both (a cover that is also premium art), the
/// public use wins, because the anonymous catalog already names it.
/// </summary>
public sealed class MediaUsageReader(ContentDb db) : IMediaUsageReader
{
    public async Task<MediaVisibility> GetVisibilityAsync(Guid mediaId, CancellationToken ct = default)
    {
        var needle = mediaId.ToString("D");
        var latest = await db.ContentReleases.AsNoTracking().GroupBy(r => r.Language)
            .Select(g => new { Language = g.Key, Version = g.Max(r => r.Version) }).ToListAsync(ct);
        var result = MediaVisibility.Unused;
        foreach (var l in latest)
        {
            // Cheap text filter in the database first; the JSON is parsed only for a release that mentions the id.
            var payload = await db.ContentReleases.AsNoTracking()
                .Where(r => r.Language == l.Language && r.Version == l.Version && r.PayloadJson.Contains(needle))
                .Select(r => r.PayloadJson).FirstOrDefaultAsync(ct);
            if (payload is null) continue;
            var found = Classify(payload, needle);
            if (found == MediaVisibility.Public) return MediaVisibility.Public;
            if (found == MediaVisibility.PremiumOnly) result = MediaVisibility.PremiumOnly;
        }
        return result;
    }

    private static MediaVisibility Classify(string payload, string id)
    {
        using var doc = JsonDocument.Parse(payload);
        var result = MediaVisibility.Unused;
        if (doc.RootElement.TryGetProperty("categories", out var categories) && UsesImage(categories, id, out _))
            return MediaVisibility.Public;
        if (doc.RootElement.TryGetProperty("questions", out var questions))
            foreach (var q in questions.EnumerateArray())
            {
                if (!q.TryGetProperty("image", out var image) || !image.TryGetProperty("id", out var imageId)
                    || !string.Equals(imageId.GetString(), id, StringComparison.OrdinalIgnoreCase)) continue;
                if (q.TryGetProperty("isFree", out var free) && free.ValueKind == JsonValueKind.True) return MediaVisibility.Public;
                result = MediaVisibility.PremiumOnly;
            }
        return result;
    }

    private static bool UsesImage(JsonElement items, string id, out JsonElement item)
    {
        foreach (var c in items.EnumerateArray())
            if (c.TryGetProperty("image", out var image) && image.TryGetProperty("id", out var imageId)
                && string.Equals(imageId.GetString(), id, StringComparison.OrdinalIgnoreCase)) { item = c; return true; }
        item = default;
        return false;
    }
}
