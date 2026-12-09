using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.Modules.Identity.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace LittleExplorers.Modules.Identity.Endpoints;

internal static class AdminEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/admin").RequireAuthorization(p => p.RequireRole(StaffRoles.Admin));
        g.MapPost("/staff", CreateStaff);
    }

    // Staff accounts exist only because an Admin created them (no public staff sign-up).
    private static async Task<IResult> CreateStaff(
        CreateStaffRequest req, UserManager<FamilyAccount> users, RoleManager<IdentityRole<Guid>> roles, TimeProvider clock)
    {
        if (Problems.AnyBlank(req.Email, req.Password)) return Problems.Validation("email", "Email and password are required.");
        var wanted = (req.Roles ?? []).Distinct(StringComparer.Ordinal).ToList();
        if (wanted.Count == 0 || wanted.Any(r => !StaffRoles.All.Contains(r)))
            return Problems.Validation("roles", $"Roles must be a non-empty subset of: {string.Join(", ", StaffRoles.All)}.");
        if (await users.FindByEmailAsync(req.Email) is not null)
            return Results.Problem("An account with this email already exists.", statusCode: StatusCodes.Status409Conflict);

        await StaffAccounts.EnsureRolesAsync(roles);
        var user = new FamilyAccount { Id = Guid.NewGuid(), UserName = req.Email, Email = req.Email, EmailConfirmed = true, CreatedAt = clock.GetUtcNow() };
        var created = await users.CreateAsync(user, req.Password);
        if (!created.Succeeded) return Problems.Validation("password", [.. created.Errors.Select(e => e.Description)]);
        await users.AddToRolesAsync(user, wanted);
        return Results.Created($"/api/v1/admin/staff/{user.Id}", new { id = user.Id, email = user.Email, roles = wanted });
    }
}
