using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests.Odt;

public sealed class OdtParagraphAreaTests
{
    private static readonly ShapeFill Gradient = new()
    {
        Kind = ShapeFillKind.Gradient,
        Opacity = 0.6,
        Gradient = new ShapeGradient { Kind = GradientKind.Radial, Stops = [new("#FF0000", 0), new("#0000FF", 1)] },
    };

    private static readonly ShapeFill Hatch = new()
    {
        Kind = ShapeFillKind.Hatch,
        Hatch = new ShapeHatch { Kind = HatchKind.Double, AngleDegrees = 30, ColorHex = "#112233", BackgroundHex = "#FFEEDD" },
    };

    [Fact]
    public void Gradient_hatch_and_transparent_areas_survive_in_paragraphs_and_styles()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Styles.Paragraph.Add(new ParagraphStyle("Boxed") { Paragraph = new ParagraphProperties { Fill = Hatch } });
        document.Body.Replace([
            new ParagraphBlock("p1", new TextParagraph("a") { Runs = [new TextRun("a")], Fill = Gradient }),
            new ParagraphBlock("p2", new TextParagraph("b") { Runs = [new TextRun("b")], Fill = ShapeFill.FromArgb(0x80336699) }),
            new ParagraphBlock("p3", new TextParagraph("c") { Runs = [new TextRun("c")], StyleName = "Boxed" }),
        ]);

        var back = OdtRoundTripTests.RoundTrip(document);

        var first = Assert.IsType<ParagraphBlock>(back.Body[0]).Content.Fill!;
        Assert.Equal(ShapeFillKind.Gradient, first.Kind);
        Assert.Equal(GradientKind.Radial, first.Gradient.Kind);
        Assert.Equal(0.6, first.Opacity, 2);
        Assert.Equal(0x80336699u, Assert.IsType<ParagraphBlock>(back.Body[1]).Content.Fill!.SolidArgb);
        var styled = back.Styles.Paragraph.Find("Boxed")!.Paragraph.Fill!;
        Assert.Equal(HatchKind.Double, styled.Hatch.Kind);
        Assert.Equal(30, styled.Hatch.AngleDegrees, 1);
        Assert.Equal("#FFEEDD", styled.Hatch.BackgroundHex, StringComparer.OrdinalIgnoreCase);
    }
}
