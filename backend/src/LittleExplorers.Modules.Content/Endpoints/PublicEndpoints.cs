using LittleExplorers.Modules.Content.Data;
using LittleExplorers.Modules.Content.Domain;
using LittleExplorers.Modules.Content.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace LittleExplorers.Modules.Content.Endpoints;

/// <summary>Anonymous, cacheable read access to published releases (F02-R7, acceptance 5).</summary>
internal static class PublicEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var g = routes.MapGroup("/content/releases");
        routes.MapGet("/content/signing-keys", SigningKeys);
        g.MapGet("/{language}", ListVersions);
        g.MapGet("/{language}/latest", Latest);
        g.MapGet("/{language}/{version:int}", ByVersion);
    }

    private static async Task<IResult> ListVersions(string language, ContentDb db)
    {
        var rows = await db.ContentReleases.AsNoTracking().Where(r => r.Language == language)
            .Select(r => new { r.Version, r.Checksum, r.Signature, r.SignatureKeyId, r.CreatedAt }).ToListAsync();
        return Results.Ok(rows.OrderBy(r => r.Version));
    }

    private static async Task<IResult> Latest(string language, ContentDb db, HttpContext http)
    {
        var rows = await db.ContentReleases.AsNoTracking().Where(r => r.Language == language).ToListAsync();
        var release = rows.OrderByDescending(r => r.Version).FirstOrDefault();
        // "latest" must not be cached for long: it moves when a new release is published.
        return release is null ? Results.NotFound() : Respond(release, http, "public, max-age=60");
    }

    private static async Task<IResult> ByVersion(string language, int version, ContentDb db, HttpContext http)
    {
        var release = await db.ContentReleases.AsNoTracking().FirstOrDefaultAsync(r => r.Language == language && r.Version == version);
        // A published version never changes, so it can be cached for a long time.
        return release is null ? Results.NotFound() : Respond(release, http, "public, max-age=31536000, immutable");
    }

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

    private static IResult Respond(ContentRelease release, HttpContext http, string cacheControl)
    {
        var etag = $"\"{release.Checksum}\"";
        http.Response.Headers.ETag = etag;
        http.Response.Headers.CacheControl = cacheControl;
        if (release.Signature is not null && release.SignatureKeyId is not null)
        {
            http.Response.Headers["X-Release-Signature"] = release.Signature;
            http.Response.Headers["X-Release-Signature-Alg"] = ReleaseSigner.Algorithm;
            http.Response.Headers["X-Release-Key-Id"] = release.SignatureKeyId;
        }
        if (http.Request.Headers.IfNoneMatch.Any(v => v == etag)) return Results.StatusCode(StatusCodes.Status304NotModified);
        return Results.Text(release.PayloadJson, "application/json");
    }
}
