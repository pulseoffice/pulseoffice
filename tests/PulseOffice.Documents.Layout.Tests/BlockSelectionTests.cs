using PulseOffice.Documents.Layout.Measurement;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class ProportionalMeasurer : ITextMeasurer
{
    public FontMetrics Metrics(FontKey font) => new(font.Size * 0.8, font.Size * 0.2, 0);

    public IReadOnlyList<double> Advances(FontKey font, string text) =>
        [.. text.Select(character => (character == 'i' ? 0.25 : 1.0) * font.Size)];
}

public sealed class BlockSelectionTests
{
    [Fact]
    public void Block_keeps_the_same_horizontal_band_on_lines_with_different_glyph_widths()
    {
        var fixture = new LayoutFixture(width: 400, height: 200, measurer: new ProportionalMeasurer());
        var narrow = fixture.Add("iiiiiiiiii");
        var wide = fixture.Add("WWWWWWWWWW");
        var layout = fixture.Layout();
        var lines = fixture.Lines(layout);
        var advance = lines[1].Line.Runs.First(run => run.SourceLength > 0).Advances[0];
        var thin = advance / 4;

        var ranges = fixture.Queries.Block(layout, 0, thin * 2.5, 0, advance * 1.5, 200);

        Assert.Equal(2, ranges.Count);
        Assert.Equal(narrow.Id, ranges[0].Start.ParagraphId);
        Assert.Equal(2, ranges[0].Start.Offset);
        Assert.Equal(6, ranges[0].End.Offset);
        Assert.Equal(wide.Id, ranges[1].Start.ParagraphId);
        Assert.Equal(0, ranges[1].Start.Offset);
        Assert.Equal(2, ranges[1].End.Offset);
    }

    [Fact]
    public void Block_skips_lines_that_end_before_the_band()
    {
        var fixture = new LayoutFixture(width: 400, height: 200, measurer: new ProportionalMeasurer());
        fixture.Add("ii");
        var wide = fixture.Add("WWWWWW");
        var layout = fixture.Layout();
        var advance = fixture.Lines(layout)[1].Line.Runs.First(run => run.SourceLength > 0).Advances[0];

        var ranges = fixture.Queries.Block(layout, 0, advance * 2.2, 0, advance * 3.1, 200);

        var only = Assert.Single(ranges);
        Assert.Equal(wide.Id, only.Start.ParagraphId);
        Assert.Equal(2, only.Start.Offset);
        Assert.Equal(4, only.End.Offset);
    }

    [Fact]
    public void Block_gives_every_visual_line_of_a_wrapped_paragraph_its_own_range()
    {
        var fixture = new LayoutFixture(width: 400, height: 400, measurer: new ProportionalMeasurer());
        var paragraph = fixture.Add(string.Join(' ', Enumerable.Repeat("WWWWWWWWWW", 12)));
        var layout = fixture.Layout();
        var lines = fixture.Lines(layout);
        Assert.True(lines.Count >= 2);
        var advance = lines[0].Line.Runs.First(run => run.SourceLength > 0).Advances[0];

        var ranges = fixture.Queries.Block(layout, 0, lines[0].Left + advance * 0.5, 0, lines[0].Left + advance * 1.5, 400);

        Assert.Equal(lines.Count, ranges.Count);
        Assert.All(ranges, range => Assert.Equal(paragraph.Id, range.Start.ParagraphId));
        Assert.Equal(lines.Select(line => line.Line.Start), ranges.Select(range => range.Start.Offset));
        Assert.All(ranges, range => Assert.Equal(2, range.End.Offset - range.Start.Offset));
    }

    [Fact]
    public void A_click_right_of_a_short_last_line_lands_on_that_line()
    {
        var fixture = new LayoutFixture(width: 400, height: 400, measurer: new ProportionalMeasurer());
        var paragraph = fixture.Add(string.Join(' ', Enumerable.Repeat("WWWWWWWWWW", 4)) + " WW");
        var layout = fixture.Layout();
        var lines = fixture.Lines(layout);
        var last = lines[^1];
        Assert.True(lines.Count >= 2);

        var hit = fixture.Queries.HitTest(layout, 0, 390, last.Top + last.Line.Height / 2);

        Assert.Equal(paragraph.Id, hit!.Value.ParagraphId);
        Assert.True(hit.Value.Offset >= last.Line.Start);
    }
}
