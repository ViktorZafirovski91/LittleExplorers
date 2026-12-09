namespace LittleExplorers.SharedKernel;

/// <summary>Staff role names shared by the Identity module (issues them) and Content (authorises by them).</summary>
public static class StaffRoles
{
    public const string Author = "Author";
    public const string Reviewer = "Reviewer";
    public const string Publisher = "Publisher";
    public const string Admin = "Admin";

    public static readonly IReadOnlyList<string> All = [Author, Reviewer, Publisher, Admin];
}

/// <summary>Lets the Content module ask who else can review, without referencing the Identity module.</summary>
public interface IStaffDirectory
{
    /// <summary>True if a Reviewer or Admin other than <paramref name="excludeUserId"/> exists.</summary>
    Task<bool> AnotherReviewerExistsAsync(Guid excludeUserId, CancellationToken ct = default);
}
