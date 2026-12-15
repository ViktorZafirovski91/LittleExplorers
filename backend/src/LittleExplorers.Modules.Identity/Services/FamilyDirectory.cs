using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.SharedKernel;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Identity.Services;

/// <summary>Answers other modules' "does this family exist" question (F06-R9 grants).</summary>
internal sealed class FamilyDirectory(IdentityDb db) : IFamilyDirectory
{
    public Task<bool> ExistsAsync(Guid familyId, CancellationToken ct = default) =>
        db.Users.AsNoTracking().AnyAsync(u => u.Id == familyId, ct);
}
