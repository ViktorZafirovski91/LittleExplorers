using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using System.Security.Claims;
using LittleExplorers.Modules.Content.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Endpoints;

/// <summary>Anonymous catalog and entitled full read access to published releases (F02-R7, F04-R9, ADR-0007 section 2).</summary>
internal static class PublicEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/content/releases");
        routes.MapGet("/content/signing-keys", SigningKeys);
        g.MapGet("/{language}", ListVersions);
        g.MapGet("/{language}/latest", Latest);
        g.MapGet("/{language}/{version:int}", ByVersion);
        // Full text including premium questions: signed-in and entitled only (ADR-0007 section 2).
        g.MapGet("/{language}/latest/full", LatestFull).RequireAuthorization();
        g.MapGet("/{language}/{version:int}/full", FullByVersion).RequireAuthorization();
    }

    private static async Task<IResult> ListVersions(string language, ContentDb db, ReleaseSigner signer)
    {
        // The checksum and signature listed are those of the public catalog, i.e. of the bytes the anonymous URLs serve.
        var rows = await db.ContentReleases.AsNoTracking().Where(r => r.Language == language)
            .Select(r => new { r.Id, r.Version, r.CatalogChecksum, r.CatalogSignature, r.CatalogSignatureKeyId, r.CreatedAt }).ToListAsync();
        var list = new List<object>();
        foreach (var r in rows.OrderBy(r => r.Version))
        {
            if (r.CatalogChecksum is not null)
            {
                list.Add(new { r.Version, Checksum = r.CatalogChecksum, Signature = r.CatalogSignature, SignatureKeyId = r.CatalogSignatureKeyId, r.CreatedAt });
                continue;
            }
            var release = await db.ContentReleases.AsNoTracking().SingleAsync(x => x.Id == r.Id);
            await ReleaseCatalog.EnsureAsync(db, signer, release);
            list.Add(new { release.Version, Checksum = release.CatalogChecksum, Signature = release.CatalogSignature, SignatureKeyId = release.CatalogSignatureKeyId, release.CreatedAt });
        }
        return Results.Ok(list);
    }

    private static async Task<IResult> Latest(string language, ContentDb db, ReleaseSigner signer, HttpContext http)
    {
        var release = await FindLatestAsync(db, language);
        // "latest" must not be cached for long: it moves when a new release is published.
        return release is null ? Results.NotFound() : await RespondCatalogAsync(release, db, signer, http, "public, max-age=60");
    }

    private static async Task<IResult> ByVersion(string language, int version, ContentDb db, ReleaseSigner signer, HttpContext http)
    {
        var release = await db.ContentReleases.AsNoTracking().FirstOrDefaultAsync(r => r.Language == language && r.Version == version);
        // A published version never changes, so it can be cached for a long time.
        return release is null ? Results.NotFound() : await RespondCatalogAsync(release, db, signer, http, "public, max-age=31536000, immutable");
    }

    private static async Task<IResult> LatestFull(string language, ClaimsPrincipal user, ContentDb db, IEntitlementReader entitlements, HttpContext http)
    {
        var release = await FindLatestAsync(db, language);
        return release is null ? Results.NotFound() : await RespondFullAsync(release, user, entitlements, http);
    }

    private static async Task<IResult> FullByVersion(string language, int version, ClaimsPrincipal user, ContentDb db, IEntitlementReader entitlements, HttpContext http)
    {
        var release = await db.ContentReleases.AsNoTracking().FirstOrDefaultAsync(r => r.Language == language && r.Version == version);
        return release is null ? Results.NotFound() : await RespondFullAsync(release, user, entitlements, http);
    }

    private static Task<ContentRelease?> FindLatestAsync(ContentDb db, string language) =>
        db.ContentReleases.AsNoTracking().Where(r => r.Language == language).OrderByDescending(r => r.Version).FirstOrDefaultAsync();

    /// <summary>
    /// Public keys that verify releases. Apps should ship the active key inside the app build and treat this list only as a
    /// way to learn about rotation: a key fetched from the same server that serves the payload proves nothing on its own.
    /// </summary>
    private static IResult SigningKeys(ReleaseSigner signer, HttpContext http)
    {
        http.Response.Headers.CacheControl = "public, max-age=3600";
        return Results.Ok(new
        {
            algorithm = ReleaseSigner.Algorithm,
            keys = signer.PublicKeys.Select(k => new { k.KeyId, k.PublicKeyPem, status = k.Active ? "active" : "retired" }),
        });
    }

    private static async Task<IResult> RespondCatalogAsync(ContentRelease release, ContentDb db, ReleaseSigner signer, HttpContext http, string cacheControl)
    {
        await ReleaseCatalog.EnsureAsync(db, signer, release);
        return Respond(release.CatalogJson!, release.CatalogChecksum!, release.CatalogSignature, release.CatalogSignatureKeyId, http, cacheControl);
    }

    /// <summary>
    /// The complete release, including premium text. Anonymous callers never reach this method (401 from the authorization
    /// policy); a signed-in family without an entitlement gets 403. The family comes from the token only.
    /// </summary>
    private static async Task<IResult> RespondFullAsync(ContentRelease release, ClaimsPrincipal user, IEntitlementReader entitlements, HttpContext http)
    {
        if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var familyId)) return Results.Unauthorized();
        if (!await entitlements.HasPremiumAsync(familyId, http.RequestAborted))
            return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Premium content needs an active subscription.");
        http.Response.Headers.Vary = "Authorization";
        // "private": a shared cache must never hand this to someone without the entitlement.
        return Respond(release.PayloadJson, release.Checksum, release.Signature, release.SignatureKeyId, http, "private, max-age=60");
    }

    private static IResult Respond(string json, string checksum, string? signature, string? keyId, HttpContext http, string cacheControl)
    {
        var etag = $"\"{checksum}\"";
        http.Response.Headers.ETag = etag;
        http.Response.Headers.CacheControl = cacheControl;
        if (signature is not null && keyId is not null)
        {
            http.Response.Headers["X-Release-Signature"] = signature;
            http.Response.Headers["X-Release-Signature-Alg"] = ReleaseSigner.Algorithm;
            http.Response.Headers["X-Release-Key-Id"] = keyId;
        }
        if (http.Request.Headers.IfNoneMatch.Any(v => v == etag)) return Results.StatusCode(StatusCodes.Status304NotModified);
        return Results.Text(json, "application/json");
    }
}
