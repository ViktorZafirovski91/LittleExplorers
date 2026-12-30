using System.Security.Claims;
using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Media.Domain;
using LittleExplorers.Modules.Media.Services;
using LittleExplorers.SharedKernel;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Microsoft.Net.Http.Headers;

namespace LittleExplorers.Modules.Media.Endpoints;

internal static class MediaEndpoints
{
    public static void Map(IEndpointRouteBuilder routes)
    {
        var read = routes.MapGroup("/cms/media").RequireAuthorization(MediaModule.ReadPolicy);
        var write = routes.MapGroup("/cms/media").RequireAuthorization(MediaModule.WritePolicy);
        read.MapGet("", List);
        read.MapGet("/rights-review", RightsReviewList);
        read.MapGet("/{id:guid}", Get);
        write.MapPost("", Upload);
        write.MapPost("/placeholder", CreatePlaceholder);
        write.MapPost("/{id:guid}/withdraw", Withdraw);

        // Local testing only (ADR-0012 open question 4): the API serves bytes until storage and a CDN exist (slice I5).
        routes.MapGet("/media/images/{hash}", Fetch).RequireRateLimiting(MediaModule.FetchRateLimitPolicy);
    }

    private static object View(MediaAsset a) => new
    {
        a.Id, Hash = a.ContentSha256, a.Width, a.Height, a.Format, a.SizeBytes, a.SourceType, a.Status,
        a.Author, a.Licence, a.Territory, a.ExpiresOn, a.AgreementRef, a.CreatedAt,
    };

    private static async Task<IResult> List(MediaDb db)
    {
        var rows = await db.MediaAssets.AsNoTracking().ToListAsync();
        return Results.Ok(rows.OrderBy(a => a.CreatedAt).ThenBy(a => a.Id).Select(View));
    }

    /// <summary>Rights/expiry review (read-only): expired, expiring within <c>withinDays</c> (1-365, default 60), or commissioned/licensed with missing rights fields.</summary>
    private static async Task<IResult> RightsReviewList(RightsReview review, int? withinDays, CancellationToken ct)
    {
        var days = withinDays ?? RightsReview.DefaultWindowDays;
        if (days is < 1 or > RightsReview.MaxWindowDays)
            return Problems.Validation("withinDays", $"withinDays must be 1-{RightsReview.MaxWindowDays}.");
        return Results.Ok(await review.RunAsync(days, ct));
    }

    private static async Task<IResult> Get(Guid id, MediaDb db)
    {
        var a = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        return a is null ? Results.NotFound() : Results.Ok(View(a));
    }

    /// <summary>
    /// Takes an asset out of use (rights expired, licence dispute, safety issue). It stops being served at once, cannot be attached or
    /// published again, and a release that still carries it is refused. Idempotent. Copies already cached by a CDN or a device need a
    /// purge or expire on their own (hosting-dependent, ADR-0012 I5).
    /// </summary>
    private static async Task<IResult> Withdraw(Guid id, MediaDb db, TimeProvider clock)
    {
        var a = await db.MediaAssets.FirstOrDefaultAsync(x => x.Id == id);
        if (a is null) return Results.NotFound();
        if (a.Status != MediaStatuses.Withdrawn)
        {
            a.Status = MediaStatuses.Withdrawn;
            a.UpdatedAt = clock.GetUtcNow();
            await db.SaveChangesAsync();
        }
        return Results.Ok(View(a));
    }

    private static IResult Respond(UploadOutcome o) => o.Status switch
    {
        UploadStatus.Created => Results.Created($"/api/v1/cms/media/{o.Asset!.Id}", View(o.Asset)),
        UploadStatus.TooLarge => Results.Problem(o.Error, statusCode: StatusCodes.Status413PayloadTooLarge),
        UploadStatus.Duplicate => Results.Problem(o.Error, statusCode: StatusCodes.Status409Conflict,
            extensions: new Dictionary<string, object?> { ["existingId"] = o.Asset!.Id }),
        _ => Problems.Validation(o.Field ?? "file", o.Error ?? "Invalid image."),
    };

    private static async Task<IResult> Upload(UploadRequest req, ClaimsPrincipal user, MediaUploads uploads, IOptions<MediaOptions> options)
    {
        if (string.IsNullOrEmpty(req.ContentBase64)) return Problems.Validation("contentBase64", "The file is required (Base64).");
        // Reject before decoding what could never fit (Base64 is 4 characters per 3 bytes).
        if (req.ContentBase64.Length > (long)options.Value.MaxBytes * 4 / 3 + 8)
            return Results.Problem($"The file is larger than {options.Value.MaxBytes} bytes.", statusCode: StatusCodes.Status413PayloadTooLarge);
        var buffer = new byte[req.ContentBase64.Length * 3 / 4 + 3];
        if (!Convert.TryFromBase64String(req.ContentBase64, buffer, out var written)) return Problems.Validation("contentBase64", "The file is not valid Base64.");
        var meta = new MediaMeta(req.SourceType ?? string.Empty, req.Author, req.Licence, req.Territory, req.ExpiresOn, req.AgreementRef);
        return Respond(await uploads.StoreAsync(buffer.AsSpan(0, written).ToArray(), meta, ActorId(user)));
    }

    private static async Task<IResult> CreatePlaceholder(PlaceholderRequest req, ClaimsPrincipal user, MediaUploads uploads)
    {
        if (string.IsNullOrWhiteSpace(req.Seed) || req.Seed.Length > 100) return Problems.Validation("seed", "Seed is required (max 100 characters).");
        var width = req.Width ?? PlaceholderImage.DefaultWidth;
        var height = req.Height ?? PlaceholderImage.DefaultHeight;
        if (width is < PlaceholderImage.MinSize or > PlaceholderImage.MaxSize) return Problems.Validation("width", $"Width must be {PlaceholderImage.MinSize}-{PlaceholderImage.MaxSize}.");
        if (height is < PlaceholderImage.MinSize or > PlaceholderImage.MaxSize) return Problems.Validation("height", $"Height must be {PlaceholderImage.MinSize}-{PlaceholderImage.MaxSize}.");
        var meta = new MediaMeta(MediaSourceTypes.Placeholder, "generated", "none (placeholder art, never published)", null, null, null);
        return Respond(await uploads.StoreAsync(PlaceholderImage.CreatePng(req.Seed, width, height), meta, ActorId(user)));
    }

    private static Guid ActorId(ClaimsPrincipal user) => Guid.Parse(user.FindFirstValue(ClaimTypes.NameIdentifier)!);

    /// <summary>
    /// Image bytes by content hash. Nothing is logged against a profile and no cookie or tracking parameter is involved. Visibility follows
    /// the latest published release (not the CMS draft): an image the release uses as a category cover or on a free question is public
    /// and immutable; one used only by premium questions needs a signed-in family with an entitlement (401 anonymous, 403 otherwise);
    /// one the latest release does not use (unpublished, or dropped) is not served.
    /// </summary>
    private static async Task<IResult> Fetch(
        string hash, ClaimsPrincipal user, MediaDb db, IMediaStorage storage, IMediaUsageReader usage, IEntitlementReader entitlements, IOptions<MediaOptions> options, HttpContext http)
    {
        if (hash.Length != 64 || !hash.All(c => char.IsAsciiDigit(c) || c is >= 'a' and <= 'f')) return Results.NotFound();
        var asset = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(a => a.ContentSha256 == hash && a.Status == MediaStatuses.Active);
        if (asset is null) return Results.NotFound();

        var visibility = await usage.GetVisibilityAsync(asset.Id, http.RequestAborted);
        if (visibility == MediaVisibility.Unused) return Results.NotFound();
        if (visibility == MediaVisibility.PremiumOnly)
        {
            if (!Guid.TryParse(user.FindFirstValue(ClaimTypes.NameIdentifier), out var familyId)) return Results.Unauthorized();
            if (!await entitlements.HasPremiumAsync(familyId, http.RequestAborted))
                return Results.Problem(statusCode: StatusCodes.Status403Forbidden, title: "Premium content needs an active subscription.");
            http.Response.Headers.Vary = "Authorization";
        }

        var bytes = await storage.ReadAsync(asset.StorageKey, http.RequestAborted);
        if (bytes is null) return Results.NotFound();
        http.Response.Headers.CacheControl = visibility == MediaVisibility.Public
            ? $"public, max-age={Math.Max(0, options.Value.PublicMaxAgeSeconds)}, immutable"
            : $"private, max-age={Math.Max(0, options.Value.PremiumMaxAgeSeconds)}";
        var contentType = asset.Format switch { ImageSanitizer.Png => "image/png", ImageSanitizer.Webp => "image/webp", _ => "image/jpeg" };
        return Results.File(bytes, contentType, entityTag: new EntityTagHeaderValue($"\"{hash}\""));
    }
}
