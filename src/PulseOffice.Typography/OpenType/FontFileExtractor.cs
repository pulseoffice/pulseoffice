using System.Buffers.Binary;

namespace PulseOffice.Typography.OpenType;

public interface IFontFileExtractor
{
    byte[] Extract(byte[] data, int collectionIndex);
}

public sealed class FontFileExtractor(OpenTypeReader reader, ISfntWriter writer) : IFontFileExtractor
{
    public FontFileExtractor() : this(new OpenTypeReader(), new SfntWriter())
    {
    }

    public byte[] Extract(byte[] data, int collectionIndex)
    {
        ArgumentNullException.ThrowIfNull(data);
        if (data.Length < 12 || BinaryPrimitives.ReadUInt32BigEndian(data) != 0x74746366) return data;

        using var stream = new MemoryStream(data, writable: false);
        var tables = reader.Tables(stream, collectionIndex);
        var faceOffset = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan(12 + (collectionIndex * 4)));
        if ((long)faceOffset + 4 > data.Length) throw new InvalidDataException("Font collection face is truncated.");
        var version = BinaryPrimitives.ReadUInt32BigEndian(data.AsSpan((int)faceOffset));

        if (tables.Any(table => (long)table.Offset + table.Length > data.Length))
            throw new InvalidDataException("Font table is truncated.");
        if (tables.Sum(table => (long)table.Length) > 2L * data.Length) throw new InvalidDataException("Font collection face is too large.");
        var copied = tables
            .Select(table => new SfntTable(table.Tag, data.AsMemory((int)table.Offset, (int)table.Length), table.CheckSum))
            .ToList();
        return writer.Write(version, copied);
    }
}
