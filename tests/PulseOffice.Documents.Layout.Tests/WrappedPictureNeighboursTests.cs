using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class WrappedPictureNeighboursTests
{
    private static AnchoredObject Picture(string paragraphId, double width, double height) =>
        new("img", new ParagraphAnchor(paragraphId), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(width), Twip.FromPoints(height)))
        {
            Placement = new ObjectPlacement(Twip.Zero, Twip.Zero),
            Wrap = WrapMode.Parallel,
        };

    [Fact]
    public void A_list_label_beside_a_picture_stays_clear_of_it()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        f.Document.Styles.List.Add(new ListStyle("B", [new ListLevel(NumberFormat.Bullet)]));
        var first = f.Add("aaa");
        f.Document.Objects.Add(Picture(first.Id, 60, 80));
        var item = f.Add("bbb", p => p with { ListStyleName = "B" });

        var line = f.Layout().Pages[0].Lines.Single(candidate => candidate.ParagraphId == item.Id);
        var label = line.Line.Runs.Single(run => run.Kind == GlyphRunKind.Label);

        Assert.True(line.Left + label.X >= 60 - 0.001, $"label at {line.Left + label.X}");
        Assert.All(line.Line.Runs.Where(run => run.Kind == GlyphRunKind.Text), run => Assert.True(line.Left + run.X >= 60 - 0.001));
    }

    [Fact]
    public void A_table_below_a_wrapped_picture_starts_under_the_picture()
    {
        var f = new LayoutFixture(width: 200, height: 400);
        var first = f.Add("aaa");
        f.Document.Objects.Add(Picture(first.Id, 60, 80));
        var cell = new TableCell(new BlockContainer([new ParagraphBlock("c1", new TextParagraph("x") { Runs = [new TextRun("x")] })]));
        f.Document.Body.Add(new TableBlock("t", [new TableRow([cell])], [Twip.FromPoints(150)]));

        var table = f.Layout().Pages[0].Tables.Single();

        Assert.True(table.Bounds.Y >= 80 - 0.001, $"table at {table.Bounds.Y}");
    }
}
