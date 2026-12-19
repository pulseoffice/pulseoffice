using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Lines;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class QueueF1bLayoutTests
{
    private PageStyle Page(LayoutFixture f) => f.Document.Styles.Page.Find(LayoutFixture.Page)!;

    [Fact]
    public void A_maximum_footnote_height_keeps_the_note_area_short_and_continues_the_rest()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        f.Document.Notes.Add(new Note("n1", NoteKind.Footnote, new BlockContainer([.. Enumerable.Range(0, 12).Select(i => new ParagraphBlock("np" + i, "note line"))])));
        var block = f.Add("body");
        block.Marks = [new NoteMark(block.Length, "n1")];
        var free = f.Layout().Pages[0].Footnotes!.Bounds.Height;
        Page(f).FootnoteMaximumHeight = Twip.FromPoints(free / 3);

        var limited = f.Layout();

        Assert.True(limited.Pages[0].Footnotes!.Bounds.Height <= free / 3 + 0.5);
        Assert.True(limited.Pages.Count > 1);
    }

    [Fact]
    public void Lines_snap_to_the_text_grid_pitch()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        f.Add("one");
        Page(f).TextGrid = new PageTextGrid { BaseHeight = 25, RubyHeight = 5 };

        var line = f.Lines(f.Layout())[0].Line;

        Assert.Equal(30, line.Height, 3);
    }

    [Fact]
    public void Grid_spacing_rounds_up_to_whole_rows()
    {
        var geometry = new GridSpacing(LineSpacingRule.Single, 10).Apply(9, 3);

        Assert.Equal(20, geometry.Height, 6);
        Assert.Equal(13, geometry.Ascent, 6);
    }

    [Fact]
    public void A_section_indent_narrows_and_shifts_its_text()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        f.Add("outside");
        f.Document.Body.Add(new SectionBlock("s1", "Section1", new BlockContainer([new ParagraphBlock("in", "inside")]))
        {
            IndentLeft = Twip.FromPoints(30),
            IndentRight = Twip.FromPoints(20),
        });

        var lines = f.Lines(f.Layout());

        Assert.Equal(lines.Single(line => line.Line.ParagraphId != "in").Left + 30, lines.Single(line => line.Line.ParagraphId == "in").Left, 3);
    }

    [Fact]
    public void A_rotated_run_makes_its_line_as_tall_as_the_turned_text()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        f.AddRuns(new TextRun("plain"));
        f.AddRuns(new TextRun("x "), new TextRun("turnedwordslong") { Rotation = 90 });

        var lines = f.Lines(f.Layout());

        Assert.True(lines[1].Line.Height > lines[0].Line.Height * 3);
        Assert.Contains(lines[1].Line.Runs, run => run.TurnedAdvances is { Count: > 0 } natural && natural.Sum() > run.Width * 3);
    }
}
