using System.Globalization;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Printing.Tests;

public sealed class RightToLeftSheetPrintTests
{
    private readonly Worksheet _sheet = new("Sheet1") { RightToLeft = true };
    private readonly StyleCatalog _styles = new();

    private sealed class Recorder : IPageCanvas
    {
        public Dictionary<string, (DocumentRect Bounds, TextAlignment Alignment)> Texts { get; } = [];
        public List<DocumentRect> Paths { get; } = [];
        public DocumentSize PageSize => new(Twip.FromPoints(595), Twip.FromPoints(842));
        public Twip MeasureText(string text, PrintFont font) => Twip.FromPoints(text.Length * 5.0);
        public void FillRectangle(DocumentRect rect, PrintColor color) { }
        public void DrawLine(DocumentPoint from, DocumentPoint to, PrintColor color, Twip thickness) { }
        public void DrawText(string text, DocumentRect bounds, PrintFont font, PrintColor color,
            TextAlignment alignment = TextAlignment.Left, TextBaseline baseline = TextBaseline.Middle) => Texts[text] = (bounds, alignment);
        public void DrawPath(PrintPath path) => Paths.Add(path.Bounds);
        public void DrawImage(PageImage image, DocumentRect bounds) { }
        public void DrawGlyphs(PrintGlyphRun run) { }
    }

    private SheetPrintDocument Document(Func<PageSetup, PageSetup>? setup = null, Func<SheetPrintOptions, SheetPrintOptions>? options = null)
    {
        var page = new PageSetup { Paper = new PaperCatalog().Default };
        var chosen = new SheetPrintOptions { Setup = setup?.Invoke(page) ?? page };
        return new SheetPrintDocument(_sheet, _styles,
            new CellPresenter(new NumberFormatter(CultureInfo.InvariantCulture, _ => DateTime.MinValue)),
            new HeaderFooterFields(CultureInfo.InvariantCulture), options?.Invoke(chosen) ?? chosen);
    }

    private static Recorder Painted(SheetPrintDocument document, int page = 0)
    {
        var recorder = new Recorder();
        document.PaintPage(page, recorder);
        return recorder;
    }

    [Fact]
    public void Columns_run_from_the_right_margin_with_the_headings_at_the_right()
    {
        _sheet.SetValue(new CellAddress(0, 0), CellValue.Text("first"));
        _sheet.SetValue(new CellAddress(0, 1), CellValue.Text("second"));

        var document = Document(setup => setup with { PrintHeadings = true });
        var texts = Painted(document).Texts;

        Assert.Equal(document.Setup.ContentArea.Right, texts["1"].Bounds.Right);
        Assert.Equal(texts["1"].Bounds.Left, texts["A"].Bounds.Right);
        Assert.Equal(texts["A"].Bounds.Left, texts["B"].Bounds.Right);
        Assert.True(texts["first"].Bounds.Left.Value > texts["second"].Bounds.Left.Value);
    }

    [Fact]
    public void The_first_page_holds_the_first_columns_and_repeated_ones_return_at_the_right()
    {
        for (var column = 0; column < 14; column++) _sheet.SetValue(new CellAddress(0, column), CellValue.Text("c" + column));

        var document = Document(options: options => options with { RepeatedColumns = 1 });
        var second = Painted(document, 1).Texts;

        Assert.True(document.PageCount > 1);
        Assert.Contains("c1", Painted(document).Texts.Keys);
        Assert.Equal(second["c0"].Bounds.Left, Painted(document).Texts["c0"].Bounds.Left);
        Assert.All(second.Where(text => text.Key != "c0"), text => Assert.True(text.Value.Bounds.Right.Value < second["c0"].Bounds.Left.Value + 200));
    }

    [Theory]
    [InlineData("Latin text wider than its cell", TextAlignment.Left)]
    [InlineData("שלום עולם שלום עולם שלום עולם", TextAlignment.Right)]
    public void Overflow_goes_where_the_text_runs(string text, TextAlignment alignment)
    {
        _sheet.SetValue(new CellAddress(0, 2), CellValue.Text(text));
        _sheet.SetValue(new CellAddress(1, 0), CellValue.Number(1));
        _sheet.SetValue(new CellAddress(1, 5), CellValue.Number(1));
        var document = Document();
        var content = document.Setup.ContentArea;
        var width = _sheet.Layout.ColumnWidth(0);
        var cell = new DocumentRect(content.Right - width * 3, content.Top, width, _sheet.Layout.RowHeight(0));

        var (bounds, shown) = Painted(document, 0).Texts[text];

        Assert.Equal(alignment, shown);
        Assert.Equal(alignment == TextAlignment.Left, bounds.Right.Value > cell.Right.Value);
        Assert.Equal(alignment == TextAlignment.Right, bounds.Left.Value < cell.Left.Value);
    }

    [Fact]
    public void Right_aligned_text_overflows_to_the_left_in_a_left_to_right_sheet_too()
    {
        _sheet.RightToLeft = false;
        var style = _styles.Intern(CellStyle.Default with { Horizontal = CellHorizontalAlignment.Right });
        _sheet[new CellAddress(0, 2)] = new Cell { Value = CellValue.Text("Latin text wider than its cell"), StyleId = style };
        _sheet.SetValue(new CellAddress(1, 0), CellValue.Number(1));

        var bounds = Painted(Document()).Texts["Latin text wider than its cell"].Bounds;

        Assert.True(bounds.Width.Value > _sheet.Layout.ColumnWidth(2).Value * 2);
    }

    [Theory]
    [InlineData(false, 1.0)]
    [InlineData(true, 0.5)]
    public void Objects_hold_their_place_from_the_right(bool centred, double scale)
    {
        _sheet.SetValue(new CellAddress(0, 2), CellValue.Number(1));
        _sheet.Objects.Add(new PlacedObject
        {
            Id = "s", Anchor = new CellAddress(0, 0), OffsetX = new Twip(100), OffsetY = new Twip(0),
            Size = new DocumentSize(new Twip(400), new Twip(200)), Content = new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle, Style = new ShapeStyle() },
        });

        var document = Document(setup => setup with { CenterHorizontally = centred, Scale = scale });
        var content = document.Setup.ContentArea;
        var used = _sheet.Layout.ColumnOffset(3).Value * scale;
        var edge = content.Right.Value - (centred ? (content.Width.Value - used) / 2 : 0);

        Assert.Contains(Painted(document).Paths, bounds => Math.Abs(bounds.Right.Value - (edge - 100 * scale)) <= 3 && Math.Abs(bounds.Width.Value - 400 * scale) <= 1);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_sparkline_beside_the_data_is_printed_in_its_cell(bool rightToLeft)
    {
        _sheet.RightToLeft = rightToLeft;
        for (var column = 0; column < 3; column++) _sheet.SetValue(new CellAddress(0, column), CellValue.Number(column + 1));
        _sheet.Sparklines.Add(new SparklineGroup
        {
            Id = "g", Kind = SparklineKind.Column,
            Sparklines = [new Sparkline(new CellAddress(0, 4), new CellRange(new CellAddress(0, 0), new CellAddress(0, 2)))],
        });

        var document = Document();
        var paths = Painted(document).Paths;

        var content = document.Setup.ContentArea;
        var before = _sheet.Layout.ColumnOffset(4);
        var width = _sheet.Layout.ColumnWidth(4);
        Assert.Equal(3, paths.Count);
        Assert.All(paths, bounds => Assert.Equal(rightToLeft ? content.Right - before - width : content.Left + before, bounds.Left));
        Assert.All(paths, bounds => Assert.Equal(width, bounds.Width));
    }
}
