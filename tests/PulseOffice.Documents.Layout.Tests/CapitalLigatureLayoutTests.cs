using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class CapitalLigatureLayoutTests
{
    private readonly LineOffsets _offsets = new(new TextClusters());
    private readonly LayoutFixture _fixture = new(width: 400, height: 400);

    private LineBox Line(TextRun run) => Line(_fixture.AddRuns(run).Id);

    private LineBox Line(string paragraph) => _fixture.Lines(_fixture.Layout()).First(line => line.ParagraphId == paragraph);

    private string Drawn(LineBox line) => string.Concat(line.Line.Runs.Select(run => run.Text));

    [Theory]
    [InlineData("և", "ԵՎ")]
    [InlineData("ß", "SS")]
    public void All_capitals_draw_the_letter_as_two_and_the_caret_steps_over_both(string letter, string capitals)
    {
        var line = Line(new TextRun("a" + letter + "b") { Case = TextCase.Upper, FontSize = 10 });

        Assert.Equal("A" + capitals + "B", Drawn(line));
        Assert.Equal([0, 5, 15, 20], Enumerable.Range(0, 4).Select(offset => _offsets.XOf(line, offset) - line.Left));
        Assert.Equal([1, 1, 2, 2], new[] { 6.0, 9, 11, 14 }.Select(x => _offsets.OffsetAt(line, line.Left + x)));
        Assert.Equal((1, 2), _offsets.SpanBetween(line, line.Left + 12, line.Left + 13));
        Assert.Equal(3, _offsets.EndOf(line));
    }

    [Fact]
    public void Small_capitals_draw_both_letters_reduced()
    {
        var line = Line(new TextRun("Աև") { SmallCaps = true, FontSize = 10 });

        Assert.Equal("ԱԵՎ", Drawn(line));
        Assert.Equal([10, 8], line.Line.Runs.Select(run => run.Font.Size));
    }

    [Fact]
    public void Capitalized_words_open_the_ligature_only_at_their_start() =>
        Assert.Equal("Եվ Բարև", Drawn(Line(new TextRun("և բարև") { Case = TextCase.Capitalize })));

    [Fact]
    public void Letter_spacing_follows_each_drawn_letter()
    {
        var line = Line(new TextRun("և") { Case = TextCase.Upper, FontSize = 10, LetterSpacing = 2 });

        Assert.Equal([7, 7], Assert.Single(line.Line.Runs).Advances);
    }

    [Fact]
    public void A_drop_capital_is_opened_too()
    {
        var block = _fixture.Add("և այլն", p => p with { DropCap = new DropCap(2, 1), Runs = [new TextRun("և այլն") { Case = TextCase.Upper }] });

        var line = Line(block.Id);

        Assert.Equal("ԵՎ", line.Line.Runs[0].Text);
        Assert.Equal(line.Line.Runs[0].Width, line.Line.Runs[1].X, 3);
    }
}
