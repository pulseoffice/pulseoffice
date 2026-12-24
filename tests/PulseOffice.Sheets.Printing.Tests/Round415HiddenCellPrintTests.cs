using System.Globalization;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Printing.Tests;

public sealed class Round415HiddenCellPrintTests
{
    private sealed class Recorder : IPageCanvas
    {
        public List<string> Texts { get; } = [];
        public List<PrintColor> Fills { get; } = [];
        public DocumentSize PageSize => new(Twip.FromPoints(595), Twip.FromPoints(842));
        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints((text?.Length ?? 0) * 5.0);
        public void FillRectangle(DocumentRect rect, PrintColor color) => Fills.Add(color);
        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) { }
        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color,
            TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) => Texts.Add(text);
        public void DrawPath(PrintPath path) { }
        public void DrawImage(PageImage image, DocumentRect bounds) { }
    }

    [Fact]
    public void A_cell_with_hidden_content_still_prints_its_fill()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet.SetValue(CellAddress.First, CellValue.Number(42));
        sheet.SetStyle(CellAddress.First, workbook.Styles.Intern(workbook.Styles.Get(0) with { HideAll = true, BackgroundHex = "#FF0000" }));
        sheet.Protection = new SheetProtection { IsEnabled = true };
        var recorder = new Recorder();

        new SheetPrintDocument(sheet, workbook.Styles,
            new CellPresenter(new NumberFormatter(CultureInfo.InvariantCulture, _ => DateTime.MinValue)),
            new HeaderFooterFields(CultureInfo.InvariantCulture),
            new SheetPrintOptions { Setup = new PageSetup { Paper = new PaperCatalog().Default } }).PaintPage(0, recorder);

        Assert.Contains(PrintColor.FromHex("#FF0000"), recorder.Fills);
        Assert.DoesNotContain("42", recorder.Texts);
    }
}
