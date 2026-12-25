using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using Xunit;

namespace PulseOffice.Sheets.Printing.Tests;

public sealed class CellReadingPrintTests
{
    private readonly CellReading _reading = new();

    [Theory]
    [InlineData("12.50 ج.م.", "\u200E12.50 ج.م.\u200F")]
    [InlineData("12.50 ج.م.\u200F", "\u200E12.50 ج.م.\u200F")]
    [InlineData("12.50 €", "12.50 €")]
    public void The_dot_of_a_right_to_left_currency_stays_with_it(string text, string expected) =>
        Assert.Equal(new ReadCell(expected, false), _reading.Read(new FormattedCell(text, null, true), CellStyle.Default));

    [Fact]
    public void Text_follows_the_direction_of_the_cell()
    {
        Assert.Equal(new ReadCell("شركة.", true), _reading.Read(new FormattedCell("شركة.", null, false), CellStyle.Default));
        Assert.Equal(new ReadCell("شركة.", false), _reading.Read(new FormattedCell("شركة.", null, false), CellStyle.Default with { Direction = CellTextDirection.LeftToRight }));
        Assert.Equal(new ReadCell("12 ج.م.", true), _reading.Read(new FormattedCell("12 ج.م.", null, true), CellStyle.Default with { Direction = CellTextDirection.RightToLeft }));
    }

    [Theory]
    [InlineData("شركة", TextAlignment.Right)]
    [InlineData("Company", TextAlignment.Left)]
    public void General_alignment_prints_as_on_the_screen(string text, TextAlignment expected)
    {
        var cell = new DocumentRect(new Twip(0), new Twip(0), Twip.FromPoints(100), Twip.FromPoints(15));
        var recorder = new Recorder();

        new SheetCellTextPainter().Paint(recorder, new SheetCellText(new FormattedCell(text, null, false), CellStyle.Default, cell, cell, PrintColor.Black));

        Assert.Equal((text, expected), Assert.Single(recorder.Texts));
    }

    private sealed class Recorder : IPageCanvas
    {
        public List<(string Text, TextAlignment Alignment)> Texts { get; } = [];
        public DocumentSize PageSize => new(Twip.FromPoints(595), Twip.FromPoints(842));
        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints(text.Length * 5.0);
        public void FillRectangle(DocumentRect rect, PrintColor color) { }
        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) { }
        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color,
            TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) => Texts.Add((text, alignment));
        public void DrawPath(PrintPath path) { }
        public void DrawImage(PageImage image, DocumentRect bounds) { }
        public void DrawGlyphs(PrintGlyphRun run) { }
    }
}
