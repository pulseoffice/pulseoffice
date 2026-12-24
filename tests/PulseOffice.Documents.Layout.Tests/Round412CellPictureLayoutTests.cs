using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round412CellPictureLayoutTests
{
    [Fact]
    public void A_picture_inline_in_a_body_table_cell_is_laid_out()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        var inner = new ParagraphBlock("cp", new TextParagraph("x") { Runs = [new TextRun("x")] });
        f.Document.Body.Add(new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([inner]))])], [Twip.FromPoints(200)]));
        f.Document.Objects.Add(new AnchoredObject("pic", new AsCharacterAnchor("cp"), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(30), Twip.FromPoints(20))));
        inner.State = inner.State with { Marks = [new PulseOffice.Documents.Marks.ObjectMark(0, "pic")] };

        var page = f.Layout().Pages[0];

        var box = Assert.Single(page.Objects, box => box.ObjectId == "pic" && box.Layer == ObjectLayer.Inline);
        var cell = page.Tables.Single().Cells.Single();
        Assert.True(box.Bounds.X >= cell.Bounds.X && box.Bounds.Right <= cell.Bounds.Right + 0.5);
    }

    [Fact]
    public void A_picture_in_a_turned_cell_turns_with_its_text_and_stays_inside()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        var inner = new ParagraphBlock("cp", new TextParagraph("x") { Runs = [new TextRun("x")] });
        var turned = new TableCell(new BlockContainer([inner])) { TextDirection = CellTextDirection.BottomToTop };
        f.Document.Body.Add(new TableBlock("t", [new TableRow([turned])], [Twip.FromPoints(60)]));
        f.Document.Objects.Add(new AnchoredObject("pic", new AsCharacterAnchor("cp"), new TextBoxContent(new BlockContainer()), new DocumentSize(Twip.FromPoints(50), Twip.FromPoints(20))));
        inner.State = inner.State with { Marks = [new PulseOffice.Documents.Marks.ObjectMark(0, "pic")] };

        var page = f.Layout().Pages[0];

        var box = Assert.Single(page.Objects, box => box.ObjectId == "pic");
        var cell = page.Tables.Single().Cells.Single().Bounds;
        var seen = box.RotatedBounds;
        Assert.Equal(270, box.RotationDegrees);
        Assert.True(seen.X >= cell.X - 0.5 && seen.Right <= cell.Right + 0.5 && seen.Y >= cell.Y - 0.5 && seen.Bottom <= cell.Bottom + 0.5);
    }
}
