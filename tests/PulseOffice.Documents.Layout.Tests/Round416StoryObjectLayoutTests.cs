using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Layout.Tests;

public sealed class Round416StoryObjectLayoutTests
{
    private static DocumentSize Size(double width, double height) => new(Twip.FromPoints(width), Twip.FromPoints(height));

    private static ParagraphBlock Paragraph(string id, string text = "x") => new(id, new TextParagraph(text) { Runs = text.Length == 0 ? [] : [new TextRun(text)] });

    private static AnchoredObject Object(ObjectAnchor anchor, double width = 30, double height = 20, string id = "pic", BlockContainer? content = null) =>
        new(id, anchor, new TextBoxContent(content ?? new BlockContainer()) { AutoGrowHeight = false }, Size(width, height));

    private static void Inline(LayoutFixture f, ParagraphBlock host, string id = "pic")
    {
        f.Document.Objects.Add(Object(new AsCharacterAnchor(host.Id), id: id));
        host.State = host.State with { Marks = [new ObjectMark(0, id)] };
    }

    private static PageStyle WithHeader(LayoutFixture f, params Block[] blocks)
    {
        var style = f.Document.Styles.Page.Find(LayoutFixture.Page)!;
        style.Header.Enabled = true;
        style.Header.Default.Replace([.. blocks]);
        return style;
    }

    [Fact]
    public void A_picture_inline_in_a_header_shows_on_every_page()
    {
        var f = new LayoutFixture(width: 200, height: 120);
        var host = Paragraph("h1");
        WithHeader(f, host);
        Inline(f, host);
        f.Add("a");
        f.Add("b", paragraph => paragraph with { PageBreakBefore = true });

        var pages = f.Layout().Pages;

        Assert.Equal(2, pages.Count);
        Assert.All(pages, page => Assert.Equal("pic", Assert.Single(page.Header!.Objects).ObjectId));
        Assert.Contains(pages[1].AllObjects, box => box.ObjectId == "pic");
        Assert.Empty(pages[0].Objects);
    }

    [Fact]
    public void Pictures_in_a_header_table_and_in_a_footer_are_laid_out()
    {
        var f = new LayoutFixture(width: 200, height: 200);
        var cell = Paragraph("hc");
        var foot = Paragraph("ft");
        var style = WithHeader(f, new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([cell]))])], [Twip.FromPoints(100)]));
        style.Footer.Enabled = true;
        style.Footer.Default.Replace([foot]);
        Inline(f, cell, "a");
        Inline(f, foot, "b");
        f.Add("body");

        var page = f.Layout().Pages[0];

        Assert.Equal("a", Assert.Single(page.Header!.Objects).ObjectId);
        var bottom = Assert.Single(page.Footer!.Objects);
        Assert.True(bottom.Bounds.Y >= page.Footer.Bounds.Y - 0.5 && bottom.Bounds.Bottom <= page.Footer.Bounds.Bottom + 0.5);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void A_picture_in_a_footnote_is_laid_out_inside_the_note_area(bool inline)
    {
        var f = new LayoutFixture(width: 200, height: 200);
        var note = Paragraph("n");
        f.Document.Notes.Add(new Note("fn", NoteKind.Footnote, new BlockContainer([note])));
        var body = f.Add("text");
        body.State = body.State with { Marks = [new NoteMark(4, "fn")] };
        if (inline) Inline(f, note);
        else f.Document.Objects.Add(Object(new ParagraphAnchor("n")));

        var page = f.Layout().Pages[0];

        var box = Assert.Single(page.Footnotes!.Objects);
        Assert.True(box.Bounds.Y >= page.Footnotes.Bounds.Y && box.Bounds.Bottom <= page.Footnotes.Bounds.Bottom + 0.5);
    }

    [Fact]
    public void A_floating_picture_in_a_cell_is_placed_in_the_cell_wraps_its_text_and_grows_the_row()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        var inner = Paragraph("cp", "abcdefgh");
        f.Document.Body.Add(new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([Paragraph("left")])), new TableCell(new BlockContainer([inner]))])], [Twip.FromPoints(100), Twip.FromPoints(200)]));
        var picture = Object(new ParagraphAnchor("cp"), 60, 50);
        picture.Placement = new ObjectPlacement(Twip.Zero, Twip.Zero) { Horizontal = HorizontalRelation.Page };
        f.Document.Objects.Add(picture);

        var page = f.Layout().Pages[0];

        var box = Assert.Single(page.Objects);
        var cell = page.Tables.Single().Cells.Single(cell => cell.Column == 1);
        Assert.Equal(ObjectLayer.Wrapped, box.Layer);
        Assert.True(box.Bounds.X >= cell.Bounds.X && box.Bounds.Bottom <= cell.Bounds.Bottom + 0.5);
        Assert.True(cell.Lines.First().Left >= box.Bounds.Right - 0.5);
    }

    [Fact]
    public void A_floating_picture_not_laid_out_in_its_cell_keeps_the_page_position()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        f.Document.Body.Add(new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([Paragraph("cp")]))])], [Twip.FromPoints(100)]));
        var picture = Object(new ParagraphAnchor("cp"));
        picture.LayoutInCell = false;
        picture.Placement = new ObjectPlacement(Twip.FromPoints(300), Twip.FromPoints(200)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page };
        f.Document.Objects.Add(picture);

        var box = Assert.Single(f.Layout().Pages[0].Objects);

        Assert.Equal((300, 200), (box.Bounds.X, box.Bounds.Y));
    }

    [Fact]
    public void Floating_header_and_footer_pictures_keep_their_page_positions()
    {
        var f = new LayoutFixture(width: 200, height: 200);
        var foot = Paragraph("ft");
        var style = WithHeader(f, Paragraph("h1"));
        style.Footer.Enabled = true;
        style.Footer.Default.Replace([foot]);
        foreach (var (id, anchor, y) in new[] { ("top", "h1", 5), ("bottom", "ft", 150) })
        {
            var item = Object(new ParagraphAnchor(anchor), id: id);
            item.Placement = new ObjectPlacement(Twip.FromPoints(100), Twip.FromPoints(y)) { Horizontal = HorizontalRelation.Page, Vertical = VerticalRelation.Page };
            f.Document.Objects.Add(item);
        }
        f.Add("body");

        var page = f.Layout().Pages[0];

        Assert.Equal((100, 5), (page.Header!.Objects.Single().Bounds.X, Math.Round(page.Header.Objects.Single().Bounds.Y, 2)));
        Assert.Equal((100, 150), (page.Footer!.Objects.Single().Bounds.X, Math.Round(page.Footer.Objects.Single().Bounds.Y, 2)));
    }

    [Fact]
    public void Objects_inside_a_text_box_follow_it_and_are_drawn_over_it()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        var inner = Paragraph("bp");
        f.Add("body");
        var frame = Object(new ParagraphAnchor(f.Document.Body.Blocks[0].Id), 100, 100, "box", new BlockContainer([inner]));
        frame.ZOrder = 7;
        frame.Placement = new ObjectPlacement(Twip.FromPoints(50), Twip.FromPoints(40));
        f.Document.Objects.Add(frame);
        var floating = Object(new ParagraphAnchor("bp"), id: "in");
        floating.Placement = new ObjectPlacement(Twip.FromPoints(10), Twip.FromPoints(10));
        f.Document.Objects.Add(floating);

        var page = f.Layout().Pages[0];

        var nested = page.Objects.Single(box => box.ObjectId == "in");
        Assert.True(nested.Bounds.X >= 60 && nested.Bounds.Y >= 50);
        Assert.True(page.Children.ToList().IndexOf(nested) > page.Children.ToList().IndexOf(page.Objects.Single(box => box.ObjectId == "box")));
    }

    [Fact]
    public void Moving_a_picture_in_a_cell_or_in_a_header_is_seen_by_the_incremental_layout()
    {
        var f = new LayoutFixture(width: 400, height: 400);
        WithHeader(f, Paragraph("h1"));
        f.Document.Body.Add(new TableBlock("t", [new TableRow([new TableCell(new BlockContainer([Paragraph("cp")]))])], [Twip.FromPoints(200)]));
        f.Document.Objects.Add(Object(new ParagraphAnchor("cp"), id: "cell"));
        f.Document.Objects.Add(Object(new ParagraphAnchor("h1"), id: "head"));
        var before = f.Layout();

        foreach (var item in f.Document.Objects.All) item.Placement = item.Placement with { X = Twip.FromPoints(15) };
        var after = f.Engine.Relayout(f.Document, before);

        double Left(DocumentLayout layout, string id) => layout.Pages[0].AllObjects.Single(box => box.ObjectId == id).Bounds.X;
        Assert.Equal(15, Left(after, "cell") - Left(before, "cell"), 2);
        Assert.Equal(15, Left(after, "head") - Left(before, "head"), 2);
    }

    [Fact]
    public void An_object_near_the_page_end_moves_up_and_the_text_above_makes_room()
    {
        var f = new LayoutFixture(width: 200, height: 200);
        ParagraphBlock last = null!;
        for (var index = 0; index < 8; index++) last = f.Add("line");
        f.Document.Objects.Add(Object(new ParagraphAnchor(last.Id), 80, 90));

        var layout = f.Layout();

        var box = Assert.Single(layout.Pages[0].Objects);
        Assert.True(box.Bounds.Bottom <= 200.01);
        Assert.DoesNotContain(layout.Pages[0].Lines, line => line.Bounds.Intersects(box.Bounds));
        Assert.Single(layout.Pages.SelectMany(page => page.Objects));
    }

    [Fact]
    public void Objects_are_not_repeated_when_typing_after_a_page_that_holds_a_moved_one()
    {
        var f = new LayoutFixture(width: 200, height: 200);
        var paragraphs = Enumerable.Range(0, 40).Select(_ => f.Add("line")).ToList();
        foreach (var index in new[] { 11, 12, 13 }) f.Document.Objects.Add(Object(new ParagraphAnchor(paragraphs[index].Id), 80, 90, "o" + index));
        var before = f.Layout();
        var edited = paragraphs[20];
        edited.Content = edited.Content with { Text = "changed", Runs = [new TextRun("changed")] };

        var after = f.Engine.Relayout(f.Document, before);
        var whole = new LayoutFixture(width: 200, height: 200).Engine.Layout(f.Document);

        Assert.Equal(whole.Pages.Select(page => string.Join(',', page.Objects.Select(box => box.ObjectId))), after.Pages.Select(page => string.Join(',', page.Objects.Select(box => box.ObjectId))));
        Assert.Equal(3, after.Pages.Sum(page => page.Objects.Count));
    }
}
