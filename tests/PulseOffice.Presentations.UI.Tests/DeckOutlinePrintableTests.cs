using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class DeckOutlinePrintableTests
{
    private sealed class Texts : IPageCanvas
    {
        public List<(string Text, PrintFont Font)> Drawn { get; } = [];

        public List<string> Headings { get; } = [];

        public DocumentSize PageSize { get; } = new(Twip.FromPoints(600), Twip.FromPoints(800));

        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints(text.Length * font.SizePoints * 0.5);

        public void FillRectangle(DocumentRect rect, PrintColor color) { }

        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) { }

        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color, TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) =>
            Drawn.Add((text, font));

        public void DrawPath(PrintPath path) { }

        public void DrawImage(PageImage image, DocumentRect bounds) { }

        public void MarkHeading(int level, string title, double topPoints) => Headings.Add(title);
    }

    [Fact]
    public void Slide_titles_and_body_levels_flow_over_pages_with_numbers_and_headings()
    {
        var slides = Enumerable.Range(1, 30)
            .Select(number => new DeckOutlineSlide(number, $"Title {number}", [(0, "First point"), (1, "Nested point")]))
            .ToList();
        var printable = new DeckOutlinePrintable(new PageSetup { Paper = new PaperCatalog().Default }, slides,
            new AverageAdvanceTextMeasure(), new TextWrapper(), "Helvetica");

        Assert.True(printable.PageCount > 1);
        var pages = Enumerable.Range(0, printable.PageCount).Select(index =>
        {
            var canvas = new Texts();
            printable.PaintPage(index, canvas);
            return canvas;
        }).ToList();

        var first = pages[0];
        Assert.Equal(("1", true), (first.Drawn[0].Text, first.Drawn[0].Font.Bold));
        Assert.Equal(("Title 1", true), (first.Drawn[1].Text, first.Drawn[1].Font.Bold));
        Assert.Equal(("First point", false), (first.Drawn[2].Text, first.Drawn[2].Font.Bold));
        Assert.Equal(30, pages.Sum(page => page.Headings.Count));
        Assert.Equal(90, pages.Sum(page => page.Drawn.Count(drawn => !char.IsDigit(drawn.Text[0]))));
    }
}
