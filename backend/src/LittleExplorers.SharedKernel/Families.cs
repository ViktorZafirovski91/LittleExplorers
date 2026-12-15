namespace LittleExplorers.SharedKernel;

/// <summary>
/// Lets other modules (Billing grants) check that a family exists without referencing Identity (ADR-0001, ADR-0009 section 5).
/// Implemented by Identity. Returns existence only: no account data crosses the boundary.
/// </summary>
public interface IFamilyDirectory
{
    Task<bool> ExistsAsync(Guid familyId, CancellationToken ct = default);
}
