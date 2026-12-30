using System.Buffers.Binary;
using System.Text;

namespace LittleExplorers.Modules.Media.Services;

/// <summary>A validated image rebuilt without metadata.</summary>
public sealed record CleanImage(byte[] Bytes, string Format, int Width, int Height);

/// <summary>
/// Dependency-free format check and metadata removal for PNG, JPEG and WebP (ADR-0012: format whitelist, EXIF stripped on upload).
/// The container is parsed and rebuilt from an allow-list of structural segments only: EXIF, XMP, ICC profiles, comments, text
/// chunks, thumbnails and anything after the end marker are dropped. Pixel data is copied unchanged (no re-encoding), so quality is
/// kept. The format comes from the file's magic bytes, never from a client-supplied type. Animated images are rejected.
/// Checksums inside PNG chunks are not verified (a corrupt file is only an unusable image, not a safety issue).
/// </summary>
public static class ImageSanitizer
{
    public const string Png = "png";
    public const string Webp = "webp";
    public const string Jpeg = "jpeg";

    /// <summary>Upper bound per side, a guard against decompression bombs in clients.</summary>
    public const int MaxDimension = 8192;

    public static (CleanImage? Image, string? Error) Clean(byte[] data)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length >= 8 && data.AsSpan(0, 8).SequenceEqual(PngSignature)) return CleanPng(data);
        if (data.Length >= 3 && data[0] == 0xFF && data[1] == 0xD8 && data[2] == 0xFF) return CleanJpeg(data);
        if (data.Length >= 12 && Ascii(data, 0, 4) == "RIFF" && Ascii(data, 8, 4) == "WEBP") return CleanWebp(data);
        return (null, "Only PNG, WebP and JPEG images are accepted.");
    }

    // Declared lengths (including the 2 length bytes) of the only JFIF and Adobe segments that are kept; any other length is dropped.
    private const int JfifSegmentLength = 16;
    private const int AdobeSegmentLength = 14;

    private static readonly byte[] PngSignature = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];
    private static readonly string[] PngKept = ["IHDR", "PLTE", "tRNS", "IDAT", "IEND", "gAMA", "sRGB", "cHRM"];

    private static string Ascii(byte[] d, int offset, int count) => Encoding.ASCII.GetString(d, offset, count);

    private static (CleanImage?, string?) Fail(string error) => (null, error);

    private static (CleanImage?, string?) Checked(byte[] bytes, string format, int w, int h) =>
        w <= 0 || h <= 0 || w > MaxDimension || h > MaxDimension
            ? Fail($"The image must be between 1 and {MaxDimension} pixels on each side.")
            : (new CleanImage(bytes, format, w, h), null);

    // ---- PNG
    private static (CleanImage?, string?) CleanPng(byte[] d)
    {
        using var output = new MemoryStream();
        output.Write(PngSignature);
        var pos = 8;
        int width = 0, height = 0;
        bool header = false, data = false, end = false;
        while (pos < d.Length && !end)
        {
            if (d.Length - pos < 12) return Fail("The PNG file is truncated.");
            var length = BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(pos, 4));
            if (length > (uint)(d.Length - pos - 12)) return Fail("The PNG file is truncated.");
            var type = Ascii(d, pos + 4, 4);
            var total = 12 + (int)length;
            if (!header && type != "IHDR") return Fail("The PNG file is malformed.");
            if (type == "IHDR")
            {
                if (header || length != 13) return Fail("The PNG file is malformed.");
                width = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(pos + 8, 4)), int.MaxValue);
                height = (int)Math.Min(BinaryPrimitives.ReadUInt32BigEndian(d.AsSpan(pos + 12, 4)), int.MaxValue);
                header = true;
            }
            if (PngKept.Contains(type))
            {
                output.Write(d, pos, total);
                if (type == "IDAT") data = true;
                if (type == "IEND") end = true;
            }
            else if ((type[0] & 0x20) == 0)
            {
                return Fail("The PNG file uses an unsupported critical chunk.");
            }
            pos += total;
        }
        if (!header || !data || !end) return Fail("The PNG file is incomplete.");
        return Checked(output.ToArray(), Png, width, height);
    }

    // ---- JPEG
    private static (CleanImage?, string?) CleanJpeg(byte[] d)
    {
        using var output = new MemoryStream();
        output.Write(d, 0, 2);
        var pos = 2;
        int width = 0, height = 0;
        bool frame = false, scan = false, end = false;
        while (!end)
        {
            if (pos + 1 >= d.Length) return Fail("The JPEG file is truncated.");
            if (d[pos] != 0xFF) return Fail("The JPEG file is malformed.");
            var marker = d[pos + 1];
            if (marker == 0xFF) { pos++; continue; } // fill byte
            if (marker == 0xD9)
            {
                output.Write(d, pos, 2);
                end = true;
                break;
            }
            if (marker is 0x00 or 0x01 or (>= 0xD0 and <= 0xD8)) return Fail("The JPEG file is malformed.");
            if (pos + 4 > d.Length) return Fail("The JPEG file is truncated.");
            var segmentLength = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pos + 2, 2));
            if (segmentLength < 2 || pos + 2 + segmentLength > d.Length) return Fail("The JPEG file is truncated.");
            var total = 2 + segmentLength;

            if (marker is >= 0xC0 and <= 0xCF and not (0xC4 or 0xC8 or 0xCC))
            {
                if (segmentLength < 8) return Fail("The JPEG file is malformed.");
                height = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pos + 5, 2));
                width = BinaryPrimitives.ReadUInt16BigEndian(d.AsSpan(pos + 7, 2));
                frame = true;
            }
            // Application segments (EXIF, XMP, ICC, thumbnails...) and comments are dropped; JFIF and Adobe only describe the layout.
            var metadata = marker is (>= 0xE0 and <= 0xEF) or 0xFE;
            if (!metadata) output.Write(d, pos, total);
            else if (marker == 0xE0 && segmentLength == JfifSegmentLength && Ascii(d, pos + 4, 5) == "JFIF\0")
                output.Write(d.AsSpan(pos, 2 + JfifSegmentLength)); // fixed-length copy: a bad declared length never widens what is kept
            else if (marker == 0xEE && segmentLength == AdobeSegmentLength && Ascii(d, pos + 4, 5) == "Adobe")
                output.Write(d.AsSpan(pos, 2 + AdobeSegmentLength));
            pos += total;

            if (marker == 0xDA)
            {
                scan = true;
                var start = pos;
                // entropy-coded data: runs until a marker that is neither a stuffed 0xFF00 nor a restart marker
                while (pos + 1 < d.Length && !(d[pos] == 0xFF && d[pos + 1] != 0x00 && !(d[pos + 1] is >= 0xD0 and <= 0xD7))) pos++;
                output.Write(d, start, pos - start);
            }
        }
        if (!frame || !scan) return Fail("The JPEG file is incomplete.");
        return Checked(output.ToArray(), Jpeg, width, height);
    }

    // ---- WebP
    private static (CleanImage?, string?) CleanWebp(byte[] d)
    {
        var riffSize = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(4, 4));
        if (riffSize < 4 || riffSize > (uint)(d.Length - 8)) return Fail("The WebP file is truncated.");
        var end = 8 + (int)riffSize;
        using var output = new MemoryStream();
        output.Write(d, 0, 12);
        var pos = 12;
        int width = 0, height = 0, canvasWidth = 0, canvasHeight = 0;
        var picture = false;
        while (pos < end)
        {
            if (end - pos < 8) return Fail("The WebP file is truncated.");
            var type = Ascii(d, pos, 4);
            var size = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(pos + 4, 4));
            if (size > (uint)(end - pos - 8)) return Fail("The WebP file is truncated.");
            var payload = pos + 8;
            var padded = (int)size + ((int)size & 1);
            var next = Math.Min(payload + padded, end);

            byte[]? chunk = null;
            switch (type)
            {
                case "ANIM" or "ANMF":
                    return Fail("Animated images are not accepted.");
                case "VP8X":
                    if (size < 10) return Fail("The WebP file is malformed.");
                    if ((d[payload] & 0x02) != 0) return Fail("Animated images are not accepted.");
                    chunk = d.AsSpan(payload, (int)size).ToArray();
                    chunk[0] = (byte)(chunk[0] & ~(0x20 | 0x08 | 0x04)); // the ICC, EXIF and XMP chunks are dropped, so drop their flags
                    canvasWidth = 1 + (d[payload + 4] | d[payload + 5] << 8 | d[payload + 6] << 16);
                    canvasHeight = 1 + (d[payload + 7] | d[payload + 8] << 8 | d[payload + 9] << 16);
                    break;
                case "VP8L":
                    if (size < 5 || d[payload] != 0x2F) return Fail("The WebP file is malformed.");
                    var bits = BinaryPrimitives.ReadUInt32LittleEndian(d.AsSpan(payload + 1, 4));
                    width = (int)(bits & 0x3FFF) + 1;
                    height = (int)((bits >> 14) & 0x3FFF) + 1;
                    picture = true;
                    chunk = d.AsSpan(payload, (int)size).ToArray();
                    break;
                case "VP8 ":
                    if (size < 10 || d[payload + 3] != 0x9D || d[payload + 4] != 0x01 || d[payload + 5] != 0x2A) return Fail("The WebP file is malformed.");
                    width = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(payload + 6, 2)) & 0x3FFF;
                    height = BinaryPrimitives.ReadUInt16LittleEndian(d.AsSpan(payload + 8, 2)) & 0x3FFF;
                    picture = true;
                    chunk = d.AsSpan(payload, (int)size).ToArray();
                    break;
                case "ALPH":
                    chunk = d.AsSpan(payload, (int)size).ToArray();
                    break;
            }
            if (chunk is not null) // EXIF, XMP, ICCP and unknown chunks are not copied
            {
                output.Write(d, pos, 4);
                var len = new byte[4];
                BinaryPrimitives.WriteUInt32LittleEndian(len, (uint)chunk.Length);
                output.Write(len);
                output.Write(chunk);
                if ((chunk.Length & 1) == 1) output.WriteByte(0);
            }
            pos = next;
        }
        if (!picture) return Fail("The WebP file contains no image.");
        var result = output.ToArray();
        BinaryPrimitives.WriteUInt32LittleEndian(result.AsSpan(4, 4), (uint)(result.Length - 8));
        return Checked(result, Webp, canvasWidth > 0 ? canvasWidth : width, canvasHeight > 0 ? canvasHeight : height);
    }
}
