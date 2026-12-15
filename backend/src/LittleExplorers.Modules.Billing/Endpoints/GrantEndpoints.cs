using System.Security.Claims;
using LittleExplorers.Modules.Billing.Data;
using LittleExplorers.Modules.Billing.Domain;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Billing.Endpoints;

/// <summary>
/// Staff grants (ADR-0009 section 5, F06-R9): Admin only. All writes go through <see cref="EntitlementChanges"/>, which writes the
/// audit row in the same transaction. Input is validated here; the reason is staff free text and is never logged.
/// </summary>
internal static class GrantEndpoints
{
    /// <summary>Upper bound for a staff-set expiry, counted from now: a typo such as year 3026 must not become a permanent grant.</summary>
    public const int MaxExpiryYears = 5;

    public sealed record GrantRequest(string? Plan, string? Source, DateTimeOffset? ExpiresAt, string? Reason);
    public sealed record RevokeRequest(string? Reason);
    public sealed record ExpiryRequest(DateTimeOffset? ExpiresAt, string? Reason);

    public static void Map(IEndpointRouteBuilder routes)
    {
        var admin = routes.MapGroup("/billing/admin").RequireAuthorization(BillingModule.AdminPolicy);
        admin.MapPost("/families/{familyId:guid}/grants", Grant);
        admin.MapPost("/entitlements/{id:guid}/revoke", Revoke);
        admin.MapPut("/entitlements/{id:guid}/expiry", SetExpiry);
    }

    private static async Task<IResult> Grant(Guid familyId, GrantRequest? body, ClaimsPrincipal user, EntitlementChanges changes, IFamilyDirectory families, TimeProvider time, CancellationToken ct)
    {
        if (body is null) return Bad("A request body is required.");
        if (ParsePlan(body.Plan) is not { } plan) return Bad("plan must be Premium or Family.");
        if (ParseSource(body.Source) is not { } source) return Bad("source must be manual or promo.");
        if (CheckReason(body.Reason) is { } reasonError) return Bad(reasonError);
        if (CheckExpiry(body.ExpiresAt, time) is { } expiryError) return Bad(expiryError);
        if (ActorOf(user) is not { } actor) return Results.Unauthorized();
        if (!await families.ExistsAsync(familyId, ct)) return Results.NotFound(); // no entitlement or audit row for a family that does not exist

        return await Guard(async () =>
        {
            var row = await changes.GrantAsync(familyId, plan, source, body.ExpiresAt!.Value.UtcDateTime, actor, body.Reason, ct: ct);
            return Results.Created($"/api/v1/billing/admin/entitlements/{row.Id}", new EntitlementDto(row));
        });
    }

    private static async Task<IResult> Revoke(Guid id, RevokeRequest? body, ClaimsPrincipal user, BillingDb db, EntitlementChanges changes, CancellationToken ct)
    {
        if (CheckReason(body?.Reason) is { } reasonError) return Bad(reasonError);
        if (ActorOf(user) is not { } actor) return Results.Unauthorized();
        if (!await db.Entitlements.AnyAsync(e => e.Id == id, ct)) return Results.NotFound();

        return await Guard(async () =>
        {
            var changed = await changes.RevokeAsync(id, actor, body!.Reason, ct);
            return Results.Ok(new { changed });
        });
    }

    private static async Task<IResult> SetExpiry(Guid id, ExpiryRequest? body, ClaimsPrincipal user, BillingDb db, EntitlementChanges changes, TimeProvider time, CancellationToken ct)
    {
        if (body is null) return Bad("A request body is required.");
        if (CheckReason(body.Reason) is { } reasonError) return Bad(reasonError);
        if (CheckExpiry(body.ExpiresAt, time) is { } expiryError) return Bad(expiryError);
        if (ActorOf(user) is not { } actor) return Results.Unauthorized();
        if (!await db.Entitlements.AnyAsync(e => e.Id == id, ct)) return Results.NotFound();

        return await Guard(async () =>
        {
            var changed = await changes.SetExpiryAsync(id, body.ExpiresAt!.Value.UtcDateTime, actor, body.Reason, ct);
            return Results.Ok(new { changed });
        });
    }

    /// <summary>Two staff changing the same row at once: the loser gets 409 and no half-written state (row and audit save together).</summary>
    private static async Task<IResult> Guard(Func<Task<IResult>> action)
    {
        try { return await action(); }
        catch (DbUpdateConcurrencyException) { return Results.Problem(statusCode: StatusCodes.Status409Conflict, title: "The entitlement was changed by someone else. Reload and try again."); }
    }

    private static IResult Bad(string message) => Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: message);

    private static Actor? ActorOf(ClaimsPrincipal user) =>
        Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? Actor.Staff(id) : null;

    private static EntitlementPlan? ParsePlan(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "premium" => EntitlementPlan.Premium,
        "family" => EntitlementPlan.Family,
        _ => null,
    };

    private static EntitlementSource? ParseSource(string? value) => value?.Trim().ToLowerInvariant() switch
    {
        "manual" => EntitlementSource.Manual,
        "promo" => EntitlementSource.Promo,
        _ => null,
    };

    private static string? CheckReason(string? reason)
    {
        var trimmed = reason?.Trim();
        if (string.IsNullOrEmpty(trimmed)) return "A reason is required.";
        return trimmed.Length > EntitlementChanges.MaxReasonLength ? $"The reason is longer than {EntitlementChanges.MaxReasonLength} characters." : null;
    }

    private static string? CheckExpiry(DateTimeOffset? expiresAt, TimeProvider time) =>
        expiresAt is null ? "expiresAt is required for manual and promo grants."
        : expiresAt <= time.GetUtcNow() ? "expiresAt must be in the future."
        : expiresAt > time.GetUtcNow().AddYears(MaxExpiryYears) ? $"expiresAt must be within {MaxExpiryYears} years from now."
        : null;

    /// <summary>What staff see after a grant: no provider reference, no reason.</summary>
    internal sealed record EntitlementDto(Guid Id, Guid FamilyId, string Plan, string Source, string Status, DateTime StartsAt, DateTime? ExpiresAt)
    {
        public EntitlementDto(Entitlement e) : this(e.Id, e.FamilyId, e.Plan.ToString(), e.Source.ToString().ToLowerInvariant(),
            e.Status.ToString().ToLowerInvariant(), e.StartsAt, e.ExpiresAt) { }
    }
}
