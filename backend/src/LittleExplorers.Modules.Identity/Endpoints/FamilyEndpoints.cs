using System.Security.Claims;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.Modules.Identity.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity.Endpoints;

internal static class FamilyEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/family").RequireAuthorization();
        g.MapPut("/pin", SetPin);
        g.MapPost("/pin/verify", VerifyPin).RequireRateLimiting(IdentityModule.AuthRateLimitPolicy);
        g.MapGet("/export", Export);
        g.MapPost("/delete", RequestDeletion);
        g.MapPost("/delete/cancel", CancelDeletion);
    }

    // The family is always the authenticated user; no id is accepted from the client.
    internal static Guid FamilyId(ClaimsPrincipal p) => Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);

    private static async Task<IResult> SetPin(PinRequest req, ClaimsPrincipal principal, IdentityDb db, IPasswordHasher<FamilyAccount> hasher)
    {
        if (req.Pin is not { Length: 4 } || !req.Pin.All(char.IsAsciiDigit))
            return Results.ValidationProblem(new Dictionary<string, string[]> { ["pin"] = ["PIN must be exactly 4 digits."] });
        var user = await db.Users.FirstAsync(u => u.Id == FamilyId(principal));
        user.PinHash = hasher.HashPassword(user, req.Pin);
        user.PinFailedCount = 0;
        user.PinLockedUntil = null;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }

    private static async Task<IResult> VerifyPin(
        PinRequest req, ClaimsPrincipal principal, IdentityDb db, IPasswordHasher<FamilyAccount> hasher,
        IOptions<FamilyOptions> options, TimeProvider clock)
    {
        var user = await db.Users.FirstAsync(u => u.Id == FamilyId(principal));
        var now = clock.GetUtcNow();
        if (user.PinHash is null) return Results.Problem("No PIN set.", statusCode: StatusCodes.Status409Conflict);
        if (user.PinLockedUntil > now) return Results.Problem("Too many attempts. Try later.", statusCode: StatusCodes.Status429TooManyRequests);

        var ok = hasher.VerifyHashedPassword(user, user.PinHash, req.Pin ?? string.Empty) != PasswordVerificationResult.Failed;
        if (ok)
        {
            user.PinFailedCount = 0;
            user.PinLockedUntil = null;
        }
        else if (++user.PinFailedCount >= options.Value.PinMaxAttempts)
        {
            user.PinFailedCount = 0;
            user.PinLockedUntil = now.AddMinutes(options.Value.PinLockMinutes);
        }
        await db.SaveChangesAsync();
        return ok ? Results.NoContent() : Results.Problem("Incorrect PIN.", statusCode: StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> Export(ClaimsPrincipal principal, IdentityDb db)
    {
        var id = FamilyId(principal);
        var user = await db.Users.AsNoTracking().FirstAsync(u => u.Id == id);
        var profiles = await db.ChildProfiles.AsNoTracking().Where(p => p.FamilyId == id)
            .Select(p => new { p.Id, p.DisplayName, p.Avatar, AgeBand = p.AgeBand.ToString(), p.AppLanguage, p.LearningLanguage, p.CreatedAt })
            .ToListAsync();
        var consents = await db.ConsentRecords.AsNoTracking().Where(c => c.FamilyId == id)
            .Select(c => new { c.Type, c.PolicyVersion, c.AgreedAt }).ToListAsync();
        var payload = new { account = new { user.Email, user.CreatedAt }, profiles, consents };
        return Results.File(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload), "application/json", "why-family-export.json");
    }

    private static async Task<IResult> RequestDeletion(
        DeleteAccountRequest req, ClaimsPrincipal principal, UserManager<FamilyAccount> users, TimeProvider clock)
    {
        var user = await users.FindByIdAsync(FamilyId(principal).ToString());
        if (user is null || !await users.CheckPasswordAsync(user, req.Password))
            return Results.Problem("Password incorrect.", statusCode: StatusCodes.Status403Forbidden);
        user.DeletionRequestedAt = clock.GetUtcNow();
        await users.UpdateAsync(user);
        await users.UpdateSecurityStampAsync(user); // revoke refresh tokens
        return Results.Accepted();
    }

    private static async Task<IResult> CancelDeletion(ClaimsPrincipal principal, IdentityDb db)
    {
        var user = await db.Users.FirstAsync(u => u.Id == FamilyId(principal));
        user.DeletionRequestedAt = null;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}
