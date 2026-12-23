using System.Text.RegularExpressions;
using Microsoft.Extensions.Options;

namespace LittleExplorers.Modules.Media.Services;

public sealed class MediaOptions
{
    /// <summary>Folder of the local-disk store (local testing only; object storage and a CDN are slice I5).</summary>
    public string StoragePath { get; set; } = "media-store";

    /// <summary>Largest accepted file in bytes.</summary>
    public int MaxBytes { get; set; } = 5_000_000;
}

/// <summary>Where image bytes live. Local disk now; object storage later (ADR-0012 I5) without touching callers.</summary>
public interface IMediaStorage
{
    Task SaveAsync(string key, byte[] data, CancellationToken ct = default);

    /// <summary>The stored bytes, or null if the key is unknown.</summary>
    Task<byte[]?> ReadAsync(string key, CancellationToken ct = default);
}

public sealed partial class LocalDiskMediaStorage(IOptions<MediaOptions> options) : IMediaStorage
{
    [GeneratedRegex(@"^[0-9a-f]{2}/[0-9a-f]{64}\.(png|webp|jpg)$")]
    private static partial Regex KeyPattern();

    /// <summary>The key is derived from the content hash, never from client input.</summary>
    public static string KeyFor(string sha256Hex, string format) =>
        $"{sha256Hex[..2]}/{sha256Hex}.{(format == ImageSanitizer.Jpeg ? "jpg" : format)}";

    private string PathOf(string key)
    {
        if (!KeyPattern().IsMatch(key)) throw new ArgumentException("Invalid storage key.", nameof(key));
        return Path.Combine(Path.GetFullPath(options.Value.StoragePath), key);
    }

    public async Task SaveAsync(string key, byte[] data, CancellationToken ct = default)
    {
        var path = PathOf(key);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = $"{path}.{Guid.NewGuid():N}.tmp";
        await File.WriteAllBytesAsync(temp, data, ct);
        File.Move(temp, path, overwrite: true); // same key means same bytes
    }

    public async Task<byte[]?> ReadAsync(string key, CancellationToken ct = default)
    {
        var path = PathOf(key);
        return File.Exists(path) ? await File.ReadAllBytesAsync(path, ct) : null;
    }
}
