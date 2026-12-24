using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round351FolioLayoutTests
{
    private static readonly DateTimeOffset When = new(2026, 12, 22, 9, 0, 0, TimeSpan.Zero);

    [Fact]
    public void A_text_box_draws_its_border_and_keeps_text_inside_its_padding()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        var block = f.Add("testo");
        var content = new BlockContainer([new ParagraphBlock("fp", new TextParagraph("aa") { Runs = [new TextRun("aa")] })]);
        f.Document.Objects.Add(new AnchoredObject("frame", new ParagraphAnchor(block.Id), new TextBoxContent(content) { Look = new FrameProperties { BorderColor = 0xFFFF0000, BorderWidth = 1, Padding = 5 } },
            new DocumentSize(Twip.FromPoints(60), Twip.FromPoints(30)))
        {
            Placement = new PulseOffice.Documents.Objects.ObjectPlacement(Twip.FromPoints(100), Twip.Zero),
            Wrap = WrapMode.Through,
        });

        var box = f.Layout().Pages[0].Objects.Single();

        var border = Assert.Single(box.Content.OfType<DecorationBox>(), decoration => decoration.Kind == DecorationKind.FrameBorder);
        Assert.Equal(0xFFFF0000u, border.Color);
        Assert.All(box.Lines, line => Assert.True(line.Left >= 106 - 0.001));
    }

    [Fact]
    public void A_table_inside_a_cell_shrinks_to_the_cell()
    {
        var table = new TableBlock("t", [], [Twip.FromPoints(150), Twip.FromPoints(150)]);
        var style = new TableStyleValues(new CellPadding(0, 0, 5.4, 5.4), 0, null, null, null, null);

        Assert.Equal(200, new TableItem(table, [150, 150], [], style) { Story = StoryKind.Cell }.Width(200), 6);
        Assert.Equal(300, new TableItem(table, [150, 150], [], style).Width(200), 6);
    }

    [Fact]
    public void A_removed_bold_word_is_drawn_struck_and_still_bold()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        var block = f.AddRuns(new TextRun("uno"));
        f.Document.Changes.Add(new Deletion("ct1", "Bruno", When, new BlockContainer([new ParagraphBlock("px", new TextParagraph("bold") { Runs = [new TextRun("bold") { Bold = true }] })])));
        block.State = block.State with { Marks = [new ChangeMark(0, "ct1", MarkEdge.Point)] };

        var deleted = f.Lines(f.Layout()).Where(line => line.ParagraphId == block.Id).SelectMany(line => line.Line.Runs).Where(run => run.Kind == GlyphRunKind.Citation).ToList();

        Assert.Equal("bold", string.Concat(deleted.Select(run => run.Text)));
        Assert.All(deleted, run => Assert.True(run.Style!.Strikethrough && run.Style.Bold));
    }
}
