using System.Buffers.Binary;
using System.Security.Cryptography;
using System.Text;

namespace LittleExplorers.Modules.Media.Services;

/// <summary>
/// Programmatic placeholder art (ADR-0012 placeholder rule): a flat pastel background and one neutral shape, chosen from a seed.
/// No text, no third-party material, and byte-for-byte reproducible: the pixel data is written as stored (uncompressed) deflate
/// blocks, so the output does not depend on the zlib version of the machine.
/// </summary>
public static class PlaceholderImage
{
    public const int DefaultWidth = 480;
    public const int DefaultHeight = 360; // 4:3, the hero ratio of ADR-0012
    public const int MinSize = 16;
    public const int MaxSize = 2048;

    public static byte[] CreatePng(string seed, int width = DefaultWidth, int height = DefaultHeight)
    {
        ArgumentNullException.ThrowIfNull(seed);
        if (width is < MinSize or > MaxSize || height is < MinSize or > MaxSize)
            throw new ArgumentOutOfRangeException(nameof(width), $"Size must be {MinSize}-{MaxSize} pixels per side.");

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(seed));
        byte[] palette =
        [
            (byte)(150 + hash[0] % 80), (byte)(150 + hash[1] % 80), (byte)(150 + hash[2] % 80), // flat background
            245, 245, 240,                                                                        // neutral shape
        ];
        var shape = hash[3] % 3;
        int cx = width / 2, cy = height / 2, radius = Math.Min(width, height) / 4;

        var stride = width + 1; // filter byte + one palette index per pixel
        var raw = new byte[stride * height];
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                int dx = x - cx, dy = y - cy;
                var inside = shape switch
                {
                    0 => (long)dx * dx + (long)dy * dy <= (long)radius * radius, // circle
                    1 => Math.Abs(dx) <= radius && Math.Abs(dy) <= radius,       // square
                    _ => Math.Abs(dx) + Math.Abs(dy) <= radius,                  // diamond
                };
                raw[y * stride + 1 + x] = inside ? (byte)1 : (byte)0;
            }
        }

        using var png = new MemoryStream();
        png.Write([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]);
        var ihdr = new byte[13];
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(0, 4), (uint)width);
        BinaryPrimitives.WriteUInt32BigEndian(ihdr.AsSpan(4, 4), (uint)height);
        ihdr[8] = 8; // bit depth
        ihdr[9] = 3; // colour type: palette
        WriteChunk(png, "IHDR", ihdr);
        WriteChunk(png, "PLTE", palette);
        WriteChunk(png, "IDAT", ZlibStored(raw));
        WriteChunk(png, "IEND", []);
        return png.ToArray();
    }

    private static void WriteChunk(Stream output, string type, byte[] data)
    {
        var typeBytes = Encoding.ASCII.GetBytes(type);
        var header = new byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(header, (uint)data.Length);
        output.Write(header);
        output.Write(typeBytes);
        output.Write(data);
        var crc = Crc32(Crc32(0, typeBytes), data);
        BinaryPrimitives.WriteUInt32BigEndian(header, crc);
        output.Write(header);
    }

    private static byte[] ZlibStored(byte[] data)
    {
        using var output = new MemoryStream();
        output.WriteByte(0x78);
        output.WriteByte(0x01);
        const int block = 65535;
        var offset = 0;
        var small = new byte[4];
        do
        {
            var length = Math.Min(block, data.Length - offset);
            output.WriteByte(offset + length >= data.Length ? (byte)1 : (byte)0); // final-block flag, stored type
            BinaryPrimitives.WriteUInt16LittleEndian(small.AsSpan(0, 2), (ushort)length);
            BinaryPrimitives.WriteUInt16LittleEndian(small.AsSpan(2, 2), (ushort)~length);
            output.Write(small);
            output.Write(data, offset, length);
            offset += length;
        }
        while (offset < data.Length);
        BinaryPrimitives.WriteUInt32BigEndian(small, Adler32(data));
        output.Write(small);
        return output.ToArray();
    }

    private static uint Adler32(byte[] data)
    {
        uint a = 1, b = 0;
        foreach (var value in data)
        {
            a = (a + value) % 65521;
            b = (b + a) % 65521;
        }
        return (b << 16) | a;
    }

    private static readonly uint[] CrcTable = BuildCrcTable();

    private static uint[] BuildCrcTable()
    {
        var table = new uint[256];
        for (uint n = 0; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320 ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }

    private static uint Crc32(uint previous, byte[] data)
    {
        var c = previous ^ 0xFFFFFFFF;
        foreach (var value in data) c = CrcTable[(c ^ value) & 0xFF] ^ (c >> 8);
        return c ^ 0xFFFFFFFF;
    }
}
