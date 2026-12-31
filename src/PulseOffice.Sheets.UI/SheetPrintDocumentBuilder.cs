using PulseOffice.Printing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Printing;

namespace PulseOffice.Sheets.UI;

public interface ISheetPrintDocumentBuilder
{
    IPrintableDocument? Build(PrintedDocumentName documentName);

    IPrintableDocument? Build(Workbook workbook, PrintedDocumentName documentName);

    IPrintableDocument? BuildRange(PrintedDocumentName documentName, Addressing.CellRange range);

    IPrintableDocument? BuildActiveSheet(PrintedDocumentName documentName);

    IPrintableDocument? Build(PrintedDocumentName documentName, PrintScaling? scaling) => Build(documentName);

    IPrintableDocument? BuildRange(PrintedDocumentName documentName, Addressing.CellRange range, PrintScaling? scaling) => BuildRange(documentName, range);

    IPrintableDocument? BuildActiveSheet(PrintedDocumentName documentName, PrintScaling? scaling) => BuildActiveSheet(documentName);

    IPrintableDocument? BuildAreas(PrintedDocumentName documentName, IReadOnlyList<Addressing.CellRange> areas, PrintScaling? scaling) =>
        BuildRange(documentName, areas[^1], scaling);
}

public sealed class SheetPrintDocumentBuilder(
    IActiveSheetContext context,
    ICellPresenter presenter,
    IHeaderFooterFields fields,
    Engine.Operations.ConditionalFormattingEvaluator conditional,
    PulseOffice.UI.Controls.Charts.ChartRenderer charts,
    Engine.Operations.IChartDataExtractor chartData,
    PulseOffice.UI.Controls.Printing.IPageImageCapture capture,
    PulseOffice.UI.Controls.Shapes.IDrawingObjectRenderer drawings,
    PulseOffice.Drawing.Printing.IObjectPathBuilder paths,
    ISpreadsheetLocale locale,
    PulseOffice.Drawing.Printing.IOriginalImageSources originals,
    ISheetPrintOptionsFactory options,
    ISheetCommentPrinter comments,
    PulseOffice.UI.Controls.Printing.IObjectPagePainter pages,
    PulseOffice.UI.Controls.Slicers.ISlicerRenderer slicers) : ISheetPrintDocumentBuilder
{
    public IPrintableDocument? Build(PrintedDocumentName documentName) => Build(documentName, null);

    public IPrintableDocument? Build(PrintedDocumentName documentName, PrintScaling? scaling) =>
        context.Workbook is { } workbook ? Build(workbook, context.Engine, documentName, _ => true, scaling) : null;

    public IPrintableDocument? Build(Workbook workbook, PrintedDocumentName documentName) => Build(workbook, null, documentName, _ => true, null);

    public IPrintableDocument? BuildActiveSheet(PrintedDocumentName documentName) => BuildActiveSheet(documentName, null);

    public IPrintableDocument? BuildActiveSheet(PrintedDocumentName documentName, PrintScaling? scaling) =>
        context.Workbook is { } workbook && context.SheetIndex >= 0 && context.SheetIndex < workbook.Sheets.Count
            ? Build(workbook, context.Engine, documentName, index => index == context.SheetIndex, scaling)
            : null;

    public IPrintableDocument? BuildRange(PrintedDocumentName documentName, Addressing.CellRange range) => BuildRange(documentName, range, null);

    public IPrintableDocument? BuildRange(PrintedDocumentName documentName, Addressing.CellRange range, PrintScaling? scaling)
    {
        if (context.Workbook is not { } workbook || context.SheetIndex < 0 || context.SheetIndex >= workbook.Sheets.Count) return null;

        var images = new SheetObjectRasterizer(workbook, charts, chartData, capture, drawings, paths, locale.Culture, originals, pages, slicers);
        var part = Parts(workbook, context.Engine, context.SheetIndex, documentName, images, [range], scaling: scaling).Single();
        return part.PageCount > 0 ? part : null;
    }

    public IPrintableDocument? BuildAreas(PrintedDocumentName documentName, IReadOnlyList<Addressing.CellRange> areas, PrintScaling? scaling)
    {
        ArgumentNullException.ThrowIfNull(areas);
        if (areas.Count == 1) return BuildRange(documentName, areas[0], scaling);
        return context.Workbook is { } workbook && context.SheetIndex >= 0 && context.SheetIndex < workbook.Sheets.Count
            ? Build(workbook, context.Engine, documentName, index => index == context.SheetIndex, scaling, areas)
            : null;
    }

    private IPrintableDocument? Build(Workbook workbook, Engine.Recalculation.CalculationEngine? engine, PrintedDocumentName documentName, Func<int, bool> chosen, PrintScaling? scaling, IReadOnlyList<Addressing.CellRange>? areas = null)
    {
        ArgumentNullException.ThrowIfNull(workbook);

        var images = new SheetObjectRasterizer(workbook, charts, chartData, capture, drawings, paths, locale.Culture, originals, pages, slicers);
        var numbering = new JobPageNumbering();
        var numbered = new List<NumberedPart>();

        for (var index = 0; index < workbook.Sheets.Count; index++)
        {
            if (workbook.Sheets[index].IsHidden || !chosen(index)) continue;
            var startsSection = true;
            foreach (var part in Parts(workbook, engine, index, documentName, images, areas is null ? null : [.. areas], numbering: numbering, scaling: scaling))
            {
                if (part.PageCount == 0) continue;
                numbered.Add(new NumberedPart(part, startsSection, part.Setup.FirstPageNumber));
                startsSection = false;
            }
        }

        if (numbered.Count == 0) return null;
        numbering.Number(numbered);
        return new CompositePrintDocument([.. numbered.Select(part => part.Document)]);
    }

    private IEnumerable<SheetPrintDocument> Parts(Workbook workbook, Engine.Recalculation.CalculationEngine? engine, int index, PrintedDocumentName documentName, SheetObjectRasterizer images, IReadOnlyList<Addressing.CellRange?>? chosen = null, IJobPageNumbering? numbering = null, PrintScaling? scaling = null)
    {
        var sheet = workbook.Sheets[index];
        IConditionalAppearanceSource appearance = engine is not null
            ? new Engine.Operations.EngineConditionalAppearance(conditional, engine, index)
            : new NoConditionalAppearance();

        return _options.For(workbook, sheet, documentName, chosen).Select(options => scaling is null ? options : options with
        {
            Setup = options.Setup with { Scale = scaling.Scale, FitToWidthPages = scaling.PagesWide, FitToHeightPages = scaling.PagesTall },
        }).Select(options => new SheetPrintDocument(
            sheet, workbook.Styles, presenter, fields, options, conditional: appearance, images: images, numbering: numbering, comments: comments));
    }

    private readonly ISheetPrintOptionsFactory _options = options;
}
