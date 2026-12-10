using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Endpoints;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Identity.Services;

/// <summary>Answers other modules' "does this profile belong to this family" question (ADR-0007 section 3).</summary>
internal sealed class ProfileDirectory(IdentityDb db) : IProfileDirectory
{
    public async Task<ProfileInfo?> FindAsync(Guid familyId, Guid profileId, CancellationToken ct = default)
    {
        var p = await db.ChildProfiles.AsNoTracking().FirstOrDefaultAsync(x => x.Id == profileId && x.FamilyId == familyId, ct);
        return p is null ? null : new ProfileInfo(p.Id, ProfileEndpoints.BandText(p.AgeBand), p.LearningLanguage);
    }
}
