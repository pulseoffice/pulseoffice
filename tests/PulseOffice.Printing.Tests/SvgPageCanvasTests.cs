using System.Xml.Linq;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Printing.Svg;
using Xunit;

namespace PulseOffice.Printing.Tests;

public sealed class SvgPageCanvasTests
{
    private readonly SvgPageWriter _writer = new(new AverageAdvanceTextMeasure(), new ArcFlattener(), new PageImagePng(), new TextDecorationPainter());

    private sealed class OnePage(Action<IPageCanvas> paint) : IPrintableDocument
    {
        public PageSetup Setup { get; } = new() { Paper = new PaperSize("x", new DocumentSize(Twip.FromPoints(200), Twip.FromPoints(100))) };

        public int PageCount => 1;

        public void PaintPage(int index, IPageCanvas canvas) => paint(canvas);
    }

    [Fact]
    public void Text_stays_text_and_the_page_is_well_formed_svg()
    {
        var svg = _writer.Page(new OnePage(canvas =>
        {
            canvas.DrawGlyphs(new PrintGlyphRun("Ciao <&>", 10, 40, new PrintFont("Sans", 12, Bold: true), PrintColor.Black, [6, 6, 6, 6, 6, 6, 6, 6]));
            canvas.FillRectangle(new DocumentRect(Twip.FromPoints(1), Twip.FromPoints(1), Twip.FromPoints(5), Twip.FromPoints(5)), new PrintColor(255, 0, 0));
        }), 0);

        var root = XDocument.Parse(svg).Root!;
        XNamespace ns = "http://www.w3.org/2000/svg";
        var text = Assert.Single(root.Descendants(ns + "text"));
        Assert.Equal("Ciao <&>", text.Value);
        Assert.Equal("bold", (string?)text.Attribute("font-weight"));
        Assert.Equal("200pt", (string?)root.Attribute("width"));
        Assert.Equal("#FF0000", (string?)Assert.Single(root.Descendants(ns + "rect")).Attribute("fill"));
    }

    [Fact]
    public void Paths_and_raw_pictures_are_vector_and_embedded_png()
    {
        var outline = new ShapeOutline([new ShapeFigure([new MoveSegment(new ShapePoint(0, 0)), new LineSegment(new ShapePoint(1, 1))])]);
        var svg = _writer.InlinePage(new OnePage(canvas =>
        {
            canvas.DrawPath(new PrintPath(outline, new DocumentRect(Twip.FromPoints(10), Twip.FromPoints(10), Twip.FromPoints(20), Twip.FromPoints(20))) { Stroke = PrintColor.Black });
            canvas.DrawImage(new PageImage(1, 1, [1, 2, 3]), new DocumentRect(Twip.FromPoints(0), Twip.FromPoints(0), Twip.FromPoints(4), Twip.FromPoints(4)));
        }), 0, "a");

        Assert.Contains("d=\"M0 0 L20 20\"", svg, StringComparison.Ordinal);
        Assert.Contains("data:image/png;base64,iVBORw0KGgo", svg, StringComparison.Ordinal);
        Assert.DoesNotContain("<?xml", svg, StringComparison.Ordinal);
    }
}
