using System.Buffers.Binary;

namespace PulseOffice.Typography.OpenType;

public sealed record SfntTable(string Tag, ReadOnlyMemory<byte> Data, uint CheckSum);

public interface ISfntWriter
{
    byte[] Write(uint version, IReadOnlyList<SfntTable> tables);

    uint CheckSum(ReadOnlySpan<byte> data);
}

public sealed class SfntWriter : ISfntWriter
{
    public const uint TrueTypeVersion = 0x00010000;
    public const uint CompactVersion = 0x4F54544F;

    public byte[] Write(uint version, IReadOnlyList<SfntTable> tables)
    {
        ArgumentNullException.ThrowIfNull(tables);
        var headerLength = 12 + (tables.Count * 16);
        var total = headerLength + tables.Sum(table => Padded(table.Data.Length));
        if (total > int.MaxValue) throw new InvalidDataException("Font is too large.");
        var output = new byte[(int)total];

        BinaryPrimitives.WriteUInt32BigEndian(output, version);
        BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(4), (ushort)tables.Count);
        var power = 1;
        var exponent = 0;
        while (power * 2 <= tables.Count)
        {
            power *= 2;
            exponent++;
        }
        BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(6), (ushort)(power * 16));
        BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(8), (ushort)exponent);
        BinaryPrimitives.WriteUInt16BigEndian(output.AsSpan(10), (ushort)Math.Max(0, (tables.Count * 16) - (power * 16)));

        var cursor = headerLength;
        var ordered = tables.OrderBy(table => table.Tag, StringComparer.Ordinal).ToList();
        for (var index = 0; index < ordered.Count; index++)
        {
            var table = ordered[index];
            var record = output.AsSpan(12 + (index * 16));
            for (var letter = 0; letter < 4; letter++) record[letter] = (byte)table.Tag[letter];
            BinaryPrimitives.WriteUInt32BigEndian(record[4..], table.CheckSum);
            BinaryPrimitives.WriteUInt32BigEndian(record[8..], (uint)cursor);
            BinaryPrimitives.WriteUInt32BigEndian(record[12..], (uint)table.Data.Length);
            table.Data.Span.CopyTo(output.AsSpan(cursor));
            cursor += (int)Padded(table.Data.Length);
        }

        return output;
    }

    public uint CheckSum(ReadOnlySpan<byte> data)
    {
        uint sum = 0;
        var whole = data.Length & ~3;
        for (var i = 0; i < whole; i += 4) sum += BinaryPrimitives.ReadUInt32BigEndian(data[i..]);
        if (whole < data.Length)
        {
            Span<byte> tail = stackalloc byte[4];
            tail.Clear();
            data[whole..].CopyTo(tail);
            sum += BinaryPrimitives.ReadUInt32BigEndian(tail);
        }
        return sum;
    }

    private static long Padded(long length) => (length + 3) & ~3L;
}
