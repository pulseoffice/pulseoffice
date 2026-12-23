using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Formats.Pdf.Tests;

public sealed class Round379PdfStrokeOpacityTests
{
    [Fact]
    public void A_translucent_stroke_gets_its_own_stroke_alpha_and_leaves_the_fill_opaque()
    {
        var canvas = new PdfContentCanvas(
            new DocumentSize(new Twip(12000), new Twip(12000)),
            new PulseOffice.Formats.Pdf.Fonts.StandardPdfFonts(new PdfFontMetrics()).Create());

        canvas.DrawPath(new PrintPath(new OutlineBuilder().Ellipse(0.5, 0.5, 0.5, 0.5).Build(), new DocumentRect(new(1000), new(1000), new(3000), new(2000)))
        {
            Fill = new PrintColor(255, 0, 0),
            Stroke = new PrintColor(0, 0, 0),
            StrokeOpacity = 0.2,
        });

        Assert.Contains(canvas.UsedAlphas.Values, alpha => alpha.Fill == 1 && Math.Abs(alpha.Stroke - 0.2) < 1e-9);
    }
}
