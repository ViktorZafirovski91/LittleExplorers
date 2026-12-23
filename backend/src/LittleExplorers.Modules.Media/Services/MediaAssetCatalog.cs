using LittleExplorers.Modules.Media.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Media.Services;

/// <summary>Answers the Content module's lookups (see <see cref="IMediaAssetCatalog"/>).</summary>
public sealed class MediaAssetCatalog(MediaDb db) : IMediaAssetCatalog
{
    public async Task<IReadOnlyDictionary<Guid, MediaAssetInfo>> GetAsync(IReadOnlyCollection<Guid> ids, CancellationToken ct = default)
    {
        if (ids.Count == 0) return new Dictionary<Guid, MediaAssetInfo>();
        var list = ids.ToList();
        var rows = await db.MediaAssets.AsNoTracking().Where(a => list.Contains(a.Id)).ToListAsync(ct);
        return rows.ToDictionary(a => a.Id, a => new MediaAssetInfo(a.Id, a.ContentSha256, a.Width, a.Height, a.SourceType, a.Status, a.ExpiresOn));
    }
}
