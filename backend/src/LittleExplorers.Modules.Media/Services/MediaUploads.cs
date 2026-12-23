using System.Security.Cryptography;
using LittleExplorers.Modules.Media.Data;
using LittleExplorers.Modules.Media.Domain;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Media.Services;

public sealed record MediaMeta(string SourceType, string? Author, string? Licence, string? Territory, DateOnly? ExpiresOn, string? AgreementRef);

public enum UploadStatus { Created, Invalid, TooLarge, Duplicate }

/// <summary><paramref name="Field"/> names the offending request field for <see cref="UploadStatus.Invalid"/>; for a duplicate, <paramref name="Asset"/> is the existing asset.</summary>
public sealed record UploadOutcome(UploadStatus Status, MediaAsset? Asset, string? Field, string? Error);

/// <summary>Validates, cleans and stores one image and registers it (ADR-0012, F02-R6). Shared by the upload and placeholder endpoints.</summary>
public sealed class MediaUploads(MediaDb db, IMediaStorage storage, IOptions<MediaOptions> options, TimeProvider clock)
{
    private const int MaxText = 200;

    private static UploadOutcome Invalid(string field, string error) => new(UploadStatus.Invalid, null, field, error);

    private static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

    internal static (MediaMeta? Meta, UploadOutcome? Error) Validate(MediaMeta m)
    {
        if (!MediaSourceTypes.All.Contains(m.SourceType ?? string.Empty))
            return (null, Invalid("sourceType", "Source type must be commissioned, licensed, ai_assisted or placeholder."));
        var meta = m with
        {
            Author = Clean(m.Author), Licence = Clean(m.Licence), Territory = Clean(m.Territory), AgreementRef = Clean(m.AgreementRef),
        };
        foreach (var (field, value) in new[] { ("author", meta.Author), ("licence", meta.Licence), ("territory", meta.Territory), ("agreementRef", meta.AgreementRef) })
            if (value is { Length: > MaxText }) return (null, Invalid(field, $"At most {MaxText} characters."));
        if (MediaSourceTypes.NeedsRights(meta.SourceType!))
        {
            if (meta.Author is null) return (null, Invalid("author", "Author is required for commissioned or licensed images."));
            if (meta.Licence is null) return (null, Invalid("licence", "Licence is required for commissioned or licensed images."));
            if (meta.Territory is null) return (null, Invalid("territory", "Territory is required for commissioned or licensed images."));
            if (meta.AgreementRef is null) return (null, Invalid("agreementRef", "Agreement reference is required for commissioned or licensed images."));
        }
        return (meta, null);
    }

    public async Task<UploadOutcome> StoreAsync(byte[] raw, MediaMeta meta, Guid actorId, CancellationToken ct = default)
    {
        var (checkedMeta, error) = Validate(meta);
        if (error is not null) return error;
        if (raw.Length == 0) return Invalid("file", "The file is empty.");
        if (raw.Length > options.Value.MaxBytes)
            return new UploadOutcome(UploadStatus.TooLarge, null, "file", $"The file is larger than {options.Value.MaxBytes} bytes.");

        var (image, imageError) = ImageSanitizer.Clean(raw);
        if (image is null) return Invalid("file", imageError!);

        var hash = Convert.ToHexString(SHA256.HashData(image.Bytes)).ToLowerInvariant();
        var existing = await db.MediaAssets.AsNoTracking().FirstOrDefaultAsync(a => a.ContentSha256 == hash, ct);
        if (existing is not null) return new UploadOutcome(UploadStatus.Duplicate, existing, null, "This image is already registered.");

        var now = clock.GetUtcNow();
        var key = LocalDiskMediaStorage.KeyFor(hash, image.Format);
        await storage.SaveAsync(key, image.Bytes, ct);
        var asset = new MediaAsset
        {
            Id = Guid.NewGuid(), StorageKey = key, ContentSha256 = hash, SizeBytes = image.Bytes.Length, Format = image.Format,
            Width = image.Width, Height = image.Height,
            Author = checkedMeta!.Author, Licence = checkedMeta.Licence, Territory = checkedMeta.Territory,
            ExpiresOn = checkedMeta.ExpiresOn, AgreementRef = checkedMeta.AgreementRef,
            SourceType = checkedMeta.SourceType, Status = MediaStatuses.Active, CreatedBy = actorId, CreatedAt = now, UpdatedAt = now,
        };
        db.MediaAssets.Add(asset);
        try
        {
            await db.SaveChangesAsync(ct);
        }
        catch (DbUpdateException ex) when (IsUniqueViolation(ex))
        {
            var winner = await db.MediaAssets.AsNoTracking().FirstAsync(a => a.ContentSha256 == hash, ct);
            return new UploadOutcome(UploadStatus.Duplicate, winner, null, "This image is already registered.");
        }
        return new UploadOutcome(UploadStatus.Created, asset, null, null);
    }

    private static bool IsUniqueViolation(DbUpdateException ex)
    {
        var inner = ex.InnerException;
        if (inner is null) return false;
        var sqlState = inner.GetType().GetProperty("SqlState")?.GetValue(inner) as string;
        return sqlState == "23505" || inner.Message.Contains("UNIQUE constraint", StringComparison.OrdinalIgnoreCase);
    }
}
