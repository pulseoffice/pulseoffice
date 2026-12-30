using Avalonia.Threading;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Pages;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Printing;
using PulseOffice.UI.Controls.Printing;

namespace PulseOffice.Sheets.UI.Exchange;

public interface ISheetRangePicture
{
    ExchangeRepresentation? Capture(Workbook workbook, Worksheet sheet, CellRange range, CalculationEngine? engine);

    ExchangeRepresentation? Vector(Workbook workbook, Worksheet sheet, CellRange range, CalculationEngine? engine);
}

public sealed class SheetRangePicture(
    ICellPresenter presenter,
    IHeaderFooterFields fields,
    ConditionalFormattingEvaluator conditional,
    IPrintPageRasterizer rasterizer,
    PulseOffice.Printing.Svg.ISvgPageWriter vectors) : ISheetRangePicture
{
    private const double PixelsPerPoint = 2;
    private const double SmallestPixelsPerPoint = 0.75;
    private const double MaximumSide = 8192;
    private const double MaximumPixels = 16_000_000;
    private const long MaximumCells = 100_000;
    private const long MaximumVectorCells = 10_000;

    private readonly Margins _margins = Margins.Uniform(Twip.FromPoints(1));

    public ExchangeRepresentation? Capture(Workbook workbook, Worksheet sheet, CellRange range, CalculationEngine? engine)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        if (Extent(sheet, range) is not { } size) return null;
        var scale = Scale(size);
        if (scale < SmallestPixelsPerPoint || (long)range.RowCount * range.ColumnCount > MaximumCells)
            return new ExchangeRepresentation(ExchangeFlavor.Png, ReadOnlyMemory<byte>.Empty);

        var document = Document(workbook, sheet, range, size, engine);
        return new ExchangeRepresentation(ExchangeFlavor.Png, () => Dispatcher.UIThread.Invoke(() => rasterizer.Png(document, 0, scale))) { Size = size };
    }

    public ExchangeRepresentation? Vector(Workbook workbook, Worksheet sheet, CellRange range, CalculationEngine? engine)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        if ((long)range.RowCount * range.ColumnCount > MaximumVectorCells) return Capture(workbook, sheet, range, engine);
        if (Extent(sheet, range) is not { } size) return null;
        var document = Document(workbook, sheet, range, size, engine);
        return new ExchangeRepresentation(ExchangeFlavor.Svg, () => System.Text.Encoding.UTF8.GetBytes(vectors.Page(document, 0))) { Size = size };
    }

    private DocumentSize? Extent(Worksheet sheet, CellRange range)
    {
        var width = sheet.Layout.ColumnOffset(range.End.Column + 1) - sheet.Layout.ColumnOffset(range.Start.Column);
        var height = sheet.Layout.RowOffset(range.End.Row + 1) - sheet.Layout.RowOffset(range.Start.Row);
        return width.Value <= 0 || height.Value <= 0 ? null : new DocumentSize(width + _margins.Horizontal, height + _margins.Vertical);
    }

    private double Scale(DocumentSize size)
    {
        var (width, height) = (size.Width.ToPoints(), size.Height.ToPoints());
        return Math.Min(PixelsPerPoint, Math.Min(MaximumSide / Math.Max(width, height), Math.Sqrt(MaximumPixels / (width * height))));
    }

    private SheetPrintDocument Document(Workbook workbook, Worksheet sheet, CellRange range, DocumentSize size, CalculationEngine? engine)
    {
        var frozen = new Workbook();
        workbook.Styles.CopyTo(frozen.Styles);
        workbook.NumberFormats.CopyTo(frozen.NumberFormats);
        var target = frozen.AddSheet(sheet.Name);
        target.RightToLeft = sheet.RightToLeft;
        sheet.Layout.CopyTo(target.Layout);
        foreach (var (address, cell) in sheet.NonEmptyCellsIn(range).ToList()) target[address] = cell;
        target.Merges.AddRange(sheet.Merges.All.Where(range.IntersectsWith));

        var setup = new PageSetup { Paper = new PaperSize("range", size), Margins = _margins, HeaderHeight = Twip.Zero, FooterHeight = Twip.Zero };
        return new SheetPrintDocument(target, frozen.Styles, presenter, fields, new SheetPrintOptions { Setup = setup, Area = range },
            conditional: Appearance(workbook, sheet, range, engine), sparklines: Sparklines(sheet, range));
    }

    private FrozenSheetSparklines Sparklines(Worksheet sheet, CellRange range)
    {
        var live = new SheetSparklines();
        return new FrozenSheetSparklines(live.Cells(sheet).Where(range.Contains).Distinct()
            .ToDictionary(address => address, address => live.At(sheet, address)!));
    }

    private IConditionalAppearanceSource Appearance(Workbook workbook, Worksheet sheet, CellRange range, CalculationEngine? engine)
    {
        if (engine is null || sheet.ConditionalRules.Count == 0) return new NoConditionalAppearance();
        var live = new EngineConditionalAppearance(conditional, engine, workbook.IndexOf(sheet));
        return new FrozenAppearance(range.Cells().ToDictionary(address => address, address => live.At(sheet, address)));
    }

    private sealed class FrozenAppearance(IReadOnlyDictionary<CellAddress, ConditionalAppearance> cells) : IConditionalAppearanceSource
    {
        public ConditionalAppearance At(Worksheet sheet, CellAddress address) => cells.GetValueOrDefault(address, ConditionalAppearance.None);
    }
}
