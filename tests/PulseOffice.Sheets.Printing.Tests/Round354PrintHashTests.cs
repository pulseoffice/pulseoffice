using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Printing;
using PulseOffice.Sheets.Styling;
using Xunit;

namespace PulseOffice.Sheets.Printing.Tests;

public sealed class Round354PrintHashTests
{
    private sealed class Recorder : IPageCanvas
    {
        public List<string> Texts { get; } = [];
        public DocumentSize PageSize => new(Twip.FromPoints(595), Twip.FromPoints(842));
        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints((text?.Length ?? 0) * 5.0);
        public void FillRectangle(DocumentRect rect, PrintColor color) { }
        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) { }
        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color,
            TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) => Texts.Add(text);
        public void DrawPath(PrintPath path) { }
        public void DrawImage(PageImage image, DocumentRect bounds) { }
        public void DrawGlyphs(PrintGlyphRun run) { }
    }

    private static string Printed(FormattedCell formatted, double widthPoints)
    {
        var cell = new DocumentRect(new Twip(0), new Twip(0), Twip.FromPoints(widthPoints), Twip.FromPoints(15));
        var recorder = new Recorder();
        new SheetCellTextPainter().Paint(recorder, new SheetCellText(formatted, CellStyle.Default, cell, cell, PrintColor.Black));
        return Assert.Single(recorder.Texts);
    }

    [Fact]
    public void A_number_too_wide_for_its_column_prints_hashes_like_the_screen()
    {
        Assert.Equal("######", Printed(new FormattedCell("1.100,00 €", null, true), 30));
        Assert.Equal("433,00 €", Printed(new FormattedCell("433,00 €", null, true), 60));
    }
}
