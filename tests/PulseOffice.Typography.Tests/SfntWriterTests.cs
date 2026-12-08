using PulseOffice.Typography.OpenType;
using Xunit;

namespace PulseOffice.Typography.Tests;

public sealed class SfntWriterTests
{
    private readonly OpenTypeReader _reader = new();
    private readonly SfntWriter _writer = new();

    [Fact]
    public void A_font_rebuilt_from_its_tables_reads_the_same_face_and_tables()
    {
        var original = new SyntheticFont().Build();
        using var stream = new MemoryStream(original, writable: false);
        var tables = _reader.Tables(stream)
            .Select(table => new SfntTable(table.Tag, original.AsMemory((int)table.Offset, (int)table.Length).ToArray(), table.CheckSum))
            .Reverse()
            .ToList();

        var rebuilt = _writer.Write(SfntWriter.TrueTypeVersion, tables);

        var before = _reader.Read(original).Single();
        var after = _reader.Read(rebuilt).Single();
        Assert.Equal(before.Family, after.Family);
        Assert.Equal(before.Weight, after.Weight);
        using var rebuiltStream = new MemoryStream(rebuilt, writable: false);
        var copied = _reader.Tables(rebuiltStream);
        Assert.Equal(tables.Select(table => table.Tag).Order(StringComparer.Ordinal), copied.Select(table => table.Tag));
        Assert.All(copied, table => Assert.Equal(
            tables.Single(source => source.Tag == table.Tag).Data.ToArray(),
            rebuilt.AsSpan((int)table.Offset, (int)table.Length).ToArray()));
    }

    [Fact]
    public void The_check_sum_pads_the_last_word_with_zeros()
    {
        Assert.Equal(0x01020304u + 0x05000000u, _writer.CheckSum([1, 2, 3, 4, 5]));
    }
}
