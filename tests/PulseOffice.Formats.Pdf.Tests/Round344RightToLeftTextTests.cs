using PulseOffice.Formats.Pdf;
using PulseOffice.Formats.Pdf.Fonts;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Formats.Pdf.Tests;

public sealed class Round344RightToLeftTextTests
{
    private static PdfContentCanvas Canvas() =>
        new(new DocumentSize(new Twip(12000), new Twip(12000)), new StandardPdfFonts(new PdfFontMetrics()).Create(), bidi: new PdfBidiText());

    [Fact]
    public void A_right_to_left_glyph_run_carries_its_logical_text()
    {
        var canvas = Canvas();
        canvas.DrawGlyphs(new PrintGlyphRun("(ab)", 10, 20, new PrintFont("Helvetica", 10), PrintColor.Black, [5, 5, 5, 5]) { RightToLeft = true });

        Assert.Contains("/Span << /ActualText <FEFF0028006100620029> >> BDC", canvas.Content, StringComparison.Ordinal);
    }

    [Fact]
    public void A_left_to_right_glyph_run_has_no_actual_text()
    {
        var canvas = Canvas();
        canvas.DrawGlyphs(new PrintGlyphRun("(ab)", 10, 20, new PrintFont("Helvetica", 10), PrintColor.Black, [5, 5, 5, 5]));

        Assert.DoesNotContain("/ActualText", canvas.Content, StringComparison.Ordinal);
    }
}
