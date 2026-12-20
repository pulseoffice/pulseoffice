using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;

namespace PulseOffice.Printing.Svg;

public interface IPageImagePng
{
    byte[] Encode(PageImage image);
}

public sealed class PageImagePng : IPageImagePng
{
    private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

    private readonly uint[] _crcTable = CrcTable();

    public byte[] Encode(PageImage image)
    {
        ArgumentNullException.ThrowIfNull(image);
        var alpha = image.Alpha is { } mask && mask.Length >= image.Width * image.Height ? mask : null;
        var channels = alpha is null ? 3 : 4;
        using var output = new MemoryStream();
        output.Write(Signature);

        var header = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(header, image.Width);
        BinaryPrimitives.WriteInt32BigEndian(header.AsSpan(4), image.Height);
        header[8] = 8;
        header[9] = (byte)(alpha is null ? 2 : 6);
        Chunk(output, "IHDR", header);

        using var raw = new MemoryStream();
        using (var deflate = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
        {
            var row = new byte[1 + image.Width * channels];
            for (var y = 0; y < image.Height; y++)
            {
                for (var x = 0; x < image.Width; x++)
                {
                    var source = (y * image.Width + x) * 3;
                    var target = 1 + x * channels;
                    row[target] = image.Rgb[source];
                    row[target + 1] = image.Rgb[source + 1];
                    row[target + 2] = image.Rgb[source + 2];
                    if (alpha is not null) row[target + 3] = alpha[y * image.Width + x];
                }
                deflate.Write(row);
            }
        }
        Chunk(output, "IDAT", raw.ToArray());
        Chunk(output, "IEND", []);
        return output.ToArray();
    }

    private void Chunk(Stream output, string type, byte[] data)
    {
        Span<byte> length = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(length, data.Length);
        output.Write(length);
        var typed = new byte[4 + data.Length];
        Encoding.ASCII.GetBytes(type, typed);
        data.CopyTo(typed, 4);
        output.Write(typed);
        BinaryPrimitives.WriteUInt32BigEndian(length, Crc(typed));
        output.Write(length);
    }

    private uint Crc(byte[] data)
    {
        var crc = 0xFFFFFFFFu;
        foreach (var value in data) crc = _crcTable[(crc ^ value) & 0xFF] ^ (crc >> 8);
        return crc ^ 0xFFFFFFFFu;
    }

    private static uint[] CrcTable()
    {
        var table = new uint[256];
        for (var n = 0u; n < 256; n++)
        {
            var c = n;
            for (var k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
            table[n] = c;
        }
        return table;
    }
}
