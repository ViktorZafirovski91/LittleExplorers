using System.Security.Claims;
using LittleExplorers.Modules.Billing.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace LittleExplorers.Modules.Billing.Endpoints;

/// <summary>What the client may see of an entitlement: no provider reference or other internals (F06-R1, ADR-0009 section 5).</summary>
public sealed record EntitlementResponse(
    string Plan, string Status, DateTimeOffset? ExpiresAt, string? Source, bool CancelAtPeriodEnd, int MaxProfiles);

/// <summary>/api/v1/billing: the family is always derived from the bearer token; no family id is accepted from the client.</summary>
internal static class EntitlementEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/billing").RequireAuthorization();
        g.MapGet("/entitlement", Get);
    }

    private static async Task<IResult> Get(ClaimsPrincipal principal, IEntitlementReader reader, CancellationToken ct)
    {
        if (!Guid.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var familyId)) return Results.Unauthorized();
        var e = await reader.GetAsync(familyId, ct);
        return Results.Ok(new EntitlementResponse(
            e.Plan.ToString().ToLowerInvariant(), e.Status, e.ExpiresAt, e.Source, e.CancelAtPeriodEnd, PlanLimits.MaxProfiles(e.Plan)));
    }
}
