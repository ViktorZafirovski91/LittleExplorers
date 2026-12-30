using System.Security.Claims;
using LittleExplorers.SharedKernel;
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
        // Non-sensitive state clients need to decide what to offer (e.g. "Cancel deletion" only when pending).
        routes.MapGet("/account/status", Status).RequireAuthorization().RequireRateLimiting(IdentityModule.AuthRateLimitPolicy);
    }

    private static async Task<IResult> Status(ClaimsPrincipal principal, IdentityDb db, IOptions<FamilyOptions> options)
    {
        var id = FamilyId(principal);
        var user = await db.Users.AsNoTracking().Where(u => u.Id == id)
            .Select(u => new { u.EmailConfirmed, u.DeletionRequestedAt, PinSet = u.PinHash != null })
            .FirstOrDefaultAsync();
        if (user is null) return Results.Unauthorized();
        var scheduled = user.DeletionRequestedAt?.AddDays(options.Value.DeletionGraceDays).UtcDateTime;
        return Results.Ok(new AccountStatusResponse(user.EmailConfirmed, user.DeletionRequestedAt is not null, scheduled, user.PinSet));
    }

    // The family is always the authenticated user; no id is accepted from the client.
    internal static Guid FamilyId(ClaimsPrincipal p) => Guid.Parse(p.FindFirstValue(ClaimTypes.NameIdentifier)!);

    // Setting the first PIN needs only the session; changing it needs the current PIN or the account password,
    // so a child on a signed-in device cannot reset the parent gate.
    private static async Task<IResult> SetPin(
        SetPinRequest req, ClaimsPrincipal principal, IdentityDb db, IPasswordHasher<FamilyAccount> hasher,
        UserManager<FamilyAccount> users)
    {
        if (req.Pin is not { Length: 4 } || !req.Pin.All(char.IsAsciiDigit))
            return Problems.Validation("pin", "PIN must be exactly 4 digits.");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == FamilyId(principal));
        if (user is null) return Results.Unauthorized();
        if (user.PinHash is not null)
        {
            var proved =
                (!string.IsNullOrEmpty(req.CurrentPassword) && await users.CheckPasswordAsync(user, req.CurrentPassword))
                || (!string.IsNullOrEmpty(req.CurrentPin)
                    && hasher.VerifyHashedPassword(user, user.PinHash, req.CurrentPin) != PasswordVerificationResult.Failed);
            if (!proved) return Results.Problem("Current PIN or password required.", statusCode: StatusCodes.Status403Forbidden);
        }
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
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == FamilyId(principal));
        if (user is null) return Results.Unauthorized();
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
        user.ConcurrencyStamp = Guid.NewGuid().ToString(); // parallel guesses conflict instead of bypassing the attempt limit
        try { await db.SaveChangesAsync(); }
        catch (DbUpdateConcurrencyException) { return Results.Problem("Try again.", statusCode: StatusCodes.Status429TooManyRequests); }
        return ok ? Results.NoContent() : Results.Problem("Incorrect PIN.", statusCode: StatusCodes.Status403Forbidden);
    }

    private static async Task<IResult> Export(ClaimsPrincipal principal, IdentityDb db)
    {
        var id = FamilyId(principal);
        var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == id);
        if (user is null) return Results.Unauthorized();
        var profiles = await db.ChildProfiles.AsNoTracking().Where(p => p.FamilyId == id)
            .ToListAsync();
        var profileData = profiles.Select(p => new { p.Id, p.DisplayName, p.Avatar, AgeBand = ProfileEndpoints.BandText(p.AgeBand), p.AppLanguage, p.LearningLanguage, p.CreatedAt });
        var consents = await db.ConsentRecords.AsNoTracking().Where(c => c.FamilyId == id)
            .Select(c => new { c.Type, c.PolicyVersion, c.AgreedAt }).ToListAsync();
        var payload = new { account = new { user.Email, user.CreatedAt }, profiles = profileData, consents };
        return Results.File(System.Text.Json.JsonSerializer.SerializeToUtf8Bytes(payload), "application/json", "why-family-export.json");
    }

    private static async Task<IResult> RequestDeletion(
        DeleteAccountRequest req, ClaimsPrincipal principal, UserManager<FamilyAccount> users, RefreshTokenService refresh, TimeProvider clock, CancellationToken ct)
    {
        var user = await users.FindByIdAsync(FamilyId(principal).ToString());
        if (user is null || !await users.CheckPasswordAsync(user, req.Password))
            return Results.Problem("Password incorrect.", statusCode: StatusCodes.Status403Forbidden);
        user.DeletionRequestedAt = clock.GetUtcNow();
        await users.UpdateAsync(user);
        await users.UpdateSecurityStampAsync(user); // revoke refresh tokens
        await refresh.RevokeAllAsync(user.Id, ct);
        return Results.Accepted();
    }

    private static async Task<IResult> CancelDeletion(ClaimsPrincipal principal, IdentityDb db)
    {
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == FamilyId(principal));
        if (user is null) return Results.Unauthorized();
        user.DeletionRequestedAt = null;
        await db.SaveChangesAsync();
        return Results.NoContent();
    }
}
