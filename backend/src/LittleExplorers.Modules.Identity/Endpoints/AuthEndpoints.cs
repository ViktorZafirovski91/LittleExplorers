using System.Security.Claims;
using System.Text;
using LittleExplorers.SharedKernel;
using LittleExplorers.Modules.Identity.Data;
using LittleExplorers.Modules.Identity.Domain;
using LittleExplorers.Modules.Identity.Email;
using LittleExplorers.Modules.Identity.Services;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.BearerToken;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Identity.Endpoints;

internal static class AuthEndpoints
{
    private const string ConsentType = "terms_privacy";
    // Column sizes (family_account.Email, consent_record.PolicyVersion): longer values would be a 500 and, for the version, an account without a consent record.
    private const int MaxEmailLength = 256;
    private const int MaxPolicyVersionLength = 32;

    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/auth").RequireRateLimiting(IdentityModule.AuthRateLimitPolicy).WithAccountBodyLimit();
        g.MapPost("/register", Register);
        g.MapPost("/confirm-email", ConfirmEmail);
        g.MapPost("/login", Login);
        g.MapPost("/refresh", Refresh);
        g.MapPost("/forgot-password", ForgotPassword);
        g.MapPost("/reset-password", ResetPassword);
        g.MapPost("/logout", Logout).RequireAuthorization();
        g.MapGet("/me", Me).RequireAuthorization();
    }

    private static string Encode(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

    private static string? Decode(string code)
    {
        try { return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(code)); }
        catch (FormatException) { return null; }
    }

    // Same 202 response whether or not the email is already registered (no account enumeration).
    private static async Task<IResult> Register(
        RegisterRequest req, UserManager<FamilyAccount> users, IdentityDb db, IEmailSender email, IOptions<EmailOptions> emailOptions, IPasswordTimingEqualizer timing, TimeProvider clock, CancellationToken ct)
    {
        if (Problems.AnyBlank(req.Password))
            return Problems.Validation("password", "Password is required.");
        if (string.IsNullOrWhiteSpace(req.Email) || !req.Email.Contains('@', StringComparison.Ordinal))
            return Problems.Validation("email", "A valid email is required.");
        if (req.Email.Length > MaxEmailLength)
            return Problems.Validation("email", "A valid email is required.");
        if (!req.AcceptTerms || string.IsNullOrWhiteSpace(req.PolicyVersion) || req.PolicyVersion.Length > MaxPolicyVersionLength)
            return Problems.Validation("acceptTerms", "Terms and privacy policy must be accepted.");

        var candidate = new FamilyAccount { UserName = req.Email, Email = req.Email };
        var errors = new List<string>();
        foreach (var validator in users.PasswordValidators)
        {
            var r = await validator.ValidateAsync(users, candidate, req.Password);
            errors.AddRange(r.Errors.Select(e => e.Description));
        }
        if (errors.Count > 0)
            return Problems.Validation("password", [.. errors]);

        var existing = await users.FindByEmailAsync(req.Email);
        if (existing is not null)
        {
            timing.Spend(req.Password); // the new-account path hashes the password; do the same work here (QA D4)
            if (!existing.EmailConfirmed)
                await SendConfirmation(existing, users, email, emailOptions.Value, ct);
            else
                await email.SendAsync(req.Email, "WHY? sign-up attempt",
                    "Someone tried to register with this email, but an account already exists. If this was you, sign in or reset your password.", ct);
            return Results.Accepted();
        }

        var now = clock.GetUtcNow();
        var user = new FamilyAccount { Id = Guid.NewGuid(), UserName = req.Email, Email = req.Email, CreatedAt = now };
        var created = await users.CreateAsync(user, req.Password);
        if (!created.Succeeded)
            return Problems.Validation("email", "Registration could not be completed.");

        db.ConsentRecords.Add(new ConsentRecord
        {
            Id = Guid.NewGuid(), FamilyId = user.Id, Type = ConsentType, PolicyVersion = req.PolicyVersion, AgreedAt = now,
        });
        await db.SaveChangesAsync(ct);
        await SendConfirmation(user, users, email, emailOptions.Value, ct);
        return Results.Accepted();
    }

    private static async Task SendConfirmation(FamilyAccount user, UserManager<FamilyAccount> users, IEmailSender email, EmailOptions options, CancellationToken ct)
    {
        var token = await users.GenerateEmailConfirmationTokenAsync(user);
        var code = Encode(token);
        // The web link comes first (ADR-0014); userId/code stay in the text for the mobile app.
        var link = EmailLinks.Confirm(options, user.Id, code);
        var intro = link is null ? "" : $"Confirm your account in the browser: {link}\n\nOr enter these in the app:\n";
        await email.SendAsync(user.Email!, "Confirm your WHY? account", $"{intro}userId: {user.Id}\ncode: {code}", ct);
    }

    private static async Task<IResult> ConfirmEmail(ConfirmEmailRequest req, UserManager<FamilyAccount> users)
    {
        if (Problems.AnyBlank(req.Code)) return Results.BadRequest();
        var user = await users.FindByIdAsync(req.UserId.ToString());
        var token = Decode(req.Code);
        if (user is null || token is null) return Results.BadRequest();
        var result = await users.ConfirmEmailAsync(user, token);
        return result.Succeeded ? Results.NoContent() : Results.BadRequest();
    }

    private static async Task<IResult> Login(
        LoginRequest req, UserManager<FamilyAccount> users, SignInManager<FamilyAccount> signIn, RefreshTokenService refresh,
        IOptionsMonitor<BearerTokenOptions> bearer, IPasswordTimingEqualizer timing, TimeProvider clock, CancellationToken ct)
    {
        // One generic failure for wrong password, unknown email, unconfirmed email and lockout.
        var failed = Results.Problem("Sign-in failed.", statusCode: StatusCodes.Status401Unauthorized);
        if (Problems.AnyBlank(req.Email, req.Password)) return failed;
        var user = await users.FindByNameAsync(req.Email);
        if (user is null) { timing.Spend(req.Password); return failed; } // same work as a real check (QA D4)
        var check = await signIn.CheckPasswordSignInAsync(user, req.Password, lockoutOnFailure: true);
        if (check.IsNotAllowed || check.IsLockedOut) timing.Spend(req.Password); // Identity skips the hash for these
        if (!check.Succeeded) return failed;
        return await TokenResponse(user, await refresh.StartFamilyAsync(user, ct), signIn, bearer, clock);
    }

    private static async Task<IResult> Refresh(
        RefreshRequest req, SignInManager<FamilyAccount> signIn, RefreshTokenService refresh,
        IOptionsMonitor<BearerTokenOptions> bearer, TimeProvider clock, CancellationToken ct)
    {
        if (Problems.AnyBlank(req.RefreshToken)
            || await refresh.RotateAsync(req.RefreshToken, ct) is not { } outcome)
            return Results.Challenge(authenticationSchemes: [IdentityConstants.BearerScheme]);
        return await TokenResponse(outcome.User, outcome.RefreshToken, signIn, bearer, clock);
    }

    // Same body the bearer handler wrote before ADR-0010: {tokenType, accessToken, expiresIn, refreshToken}; only the refresh token is now ours.
    private static async Task<IResult> TokenResponse(
        FamilyAccount user, string refreshToken, SignInManager<FamilyAccount> signIn, IOptionsMonitor<BearerTokenOptions> bearer, TimeProvider clock)
    {
        var options = bearer.Get(IdentityConstants.BearerScheme);
        var properties = new AuthenticationProperties { ExpiresUtc = clock.GetUtcNow() + options.BearerTokenExpiration };
        var ticket = new AuthenticationTicket(await signIn.CreateUserPrincipalAsync(user), properties, IdentityConstants.BearerScheme);
        return TypedResults.Json(new AccessTokenResponse
        {
            AccessToken = options.BearerTokenProtector.Protect(ticket),
            ExpiresIn = (long)options.BearerTokenExpiration.TotalSeconds,
            RefreshToken = refreshToken,
        });
    }

    private static async Task<IResult> ForgotPassword(ForgotPasswordRequest req, UserManager<FamilyAccount> users, IEmailSender email, IOptions<EmailOptions> emailOptions, CancellationToken ct)
    {
        if (Problems.AnyBlank(req.Email)) return Results.Accepted();
        var user = await users.FindByEmailAsync(req.Email);
        if (user is { EmailConfirmed: true })
        {
            var token = await users.GeneratePasswordResetTokenAsync(user);
            var code = Encode(token);
            var link = EmailLinks.ResetPassword(emailOptions.Value, user.Email!, code);
            var intro = link is null ? "" : $"Choose a new password in the browser: {link}\n\nOr enter this code in the app:\n";
            await email.SendAsync(user.Email!, "Reset your WHY? password", $"{intro}code: {code}", ct);
        }
        return Results.Accepted(); // identical response either way
    }

    private static async Task<IResult> ResetPassword(ResetPasswordRequest req, UserManager<FamilyAccount> users, RefreshTokenService refresh, CancellationToken ct)
    {
        if (Problems.AnyBlank(req.Email, req.Code, req.NewPassword)) return Results.BadRequest();
        var user = await users.FindByEmailAsync(req.Email);
        var token = Decode(req.Code);
        // An unknown email answers exactly like a known email with a wrong code, so the endpoint cannot be used to find accounts.
        if (user is null || token is null) return Problems.Validation("password", "Invalid token.");
        var result = await users.ResetPasswordAsync(user, token, req.NewPassword);
        if (!result.Succeeded)
            return Problems.Validation("password", [.. result.Errors.Select(e => e.Description)]);
        await users.UpdateSecurityStampAsync(user); // revokes refresh tokens
        await refresh.RevokeAllAsync(user.Id, ct);
        return Results.NoContent();
    }

    // Read-only "who am I": lets clients (the CMS) show the right screens without probing write endpoints.
    // Roles come from the same claims the authorization policies check, so the answer cannot disagree with them.
    private static IResult Me(ClaimsPrincipal principal) => Results.Ok(new
    {
        email = principal.FindFirstValue(ClaimTypes.Email),
        roles = principal.FindAll(ClaimTypes.Role).Select(c => c.Value).Where(r => StaffRoles.All.Contains(r)).Distinct().Order().ToArray(),
    });

    private static async Task<IResult> Logout(ClaimsPrincipal principal, UserManager<FamilyAccount> users, RefreshTokenService refresh, CancellationToken ct)
    {
        var user = await users.GetUserAsync(principal);
        if (user is not null)
        {
            await users.UpdateSecurityStampAsync(user); // revokes refresh tokens
            await refresh.RevokeAllAsync(user.Id, ct);  // every family of the account, as the stamp already does for sign-in
        }
        return Results.NoContent();
    }
}
