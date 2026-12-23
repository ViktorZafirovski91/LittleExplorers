using LittleExplorers.Modules.Content.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Services;

/// <summary>
/// Tells the Media module how an image is used so it can refuse premium art to callers without an entitlement (ADR-0012, ADR-0007).
/// A category cover or a free question makes the image public; an image used only by premium questions is premium-only, even when
/// the question is archived (archiving must not publish its art); an image used by nothing is not served.
/// </summary>
public sealed class MediaUsageReader(ContentDb db) : IMediaUsageReader
{
    public async Task<MediaVisibility> GetVisibilityAsync(Guid mediaId, CancellationToken ct = default)
    {
        if (await db.Categories.AnyAsync(c => c.CoverMediaId == mediaId, ct)
            || await db.Questions.AnyAsync(q => q.HeroMediaId == mediaId && q.IsFree, ct))
            return MediaVisibility.Public;
        return await db.Questions.AnyAsync(q => q.HeroMediaId == mediaId, ct) ? MediaVisibility.PremiumOnly : MediaVisibility.Unused;
    }
}
