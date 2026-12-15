using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class LinuxF12TableMeasureTests
{
    private static readonly LayoutFixture Fixture = new();

    private readonly ITableMeasure _measure = Fixture.Services.GetRequiredService<ITableMeasure>();

    private TableBlock Single(string id, TextAlign align)
    {
        var paragraph = new ParagraphBlock(id + "p", "Nome");
        paragraph.Content = paragraph.Content with { Align = align, Explicit = ParagraphOverrides.Align };
        return new TableBlock(id, [new TableRow([new TableCell(new BlockContainer([paragraph]))])], [new Twip(200)]) { AutoWidth = true };
    }

    [Theory]
    [InlineData(TextAlign.Center)]
    [InlineData(TextAlign.Right)]
    public void Aligned_text_measures_as_wide_as_its_glyphs(TextAlign align)
    {
        var left = _measure.Widths(Fixture.Document, Single("l", TextAlign.Left), TableMeasureKind.Optimal)[0];

        Assert.Equal(left, _measure.Widths(Fixture.Document, Single("a" + align, align), TableMeasureKind.Optimal)[0], 1);
    }
}
