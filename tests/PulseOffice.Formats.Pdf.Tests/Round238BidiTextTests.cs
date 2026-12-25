using PulseOffice.Formats.Pdf;
using PulseOffice.Formats.Pdf.Fonts;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Formats.Pdf.Tests;

public sealed class Round238BidiTextTests
{
    private static string Shown(string text, IPdfBidiText? bidi)
    {
        var canvas = new PdfContentCanvas(new DocumentSize(new Twip(12000), new Twip(12000)), new StandardPdfFonts(new PdfFontMetrics()).Create(), bidi: bidi);
        canvas.DrawText(text, new DocumentRect(new Twip(0), new Twip(0), new Twip(10000), new Twip(400)), new PrintFont("Helvetica", 10), PrintColor.Black);
        var content = canvas.Content;
        return content[content.IndexOf("Tm", StringComparison.Ordinal)..];
    }

    [Fact]
    public void A_right_to_left_override_is_drawn_in_visual_order()
    {
        var shown = Shown("\u202EVWY\u202C", new PdfBidiText());

        Assert.True(shown.IndexOf('Y', StringComparison.Ordinal) < shown.IndexOf('V', StringComparison.Ordinal));
    }

    [Fact]
    public void Left_to_right_text_is_unchanged()
    {
        Assert.Equal(Shown("xyz 12", null), Shown("xyz 12", new PdfBidiText()));
    }

    [Fact]
    public void Directional_marks_are_neither_measured_nor_drawn()
    {
        var fonts = new StandardPdfFonts(new PdfFontMetrics()).Create();
        var font = new PrintFont("Helvetica", 10);

        Assert.Equal(fonts.Measure("12.50 xyz.", font), fonts.Measure("\u200E12.50 \u2068xyz.\u2069\u200F", font));
        Assert.Equal(fonts.Show("12.50", font).Sum(shown => shown.Glyphs.Count), fonts.Show("\u200E12.50\u200F", font).Sum(shown => shown.Glyphs.Count));
    }

    [Fact]
    public void A_marked_currency_keeps_its_dot_after_a_left_to_right_number()
    {
        const string text = "\u200E12.5 \u062C.\u0645.\u200F";
        var levels = new PulseOffice.Text.Rich.Bidi.BidiReordering().LineLevels(new PulseOffice.Text.Rich.Bidi.BidiAlgorithm().Resolve(text, null), 0, text.Length);

        Assert.All(levels[..6], level => Assert.Equal(0, level % 2));
        Assert.All(levels[6..10], level => Assert.Equal(1, level));
    }
}
