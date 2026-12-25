using PulseOffice.Sheets.Styling;
using PulseOffice.Charts;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls.Charts;

namespace PulseOffice.Sheets.UI.GridParts;

internal sealed class GridRenderServices
{
    public IChartDataExtractor ChartData { get; set; } = new ChartDataExtractor();

    public IChartErrorValueRefresh ChartErrorValues { get; set; } = new ChartErrorValueRefresh();

    public ChartRenderer ChartRenderer { get; set; } = new();

    public PulseOffice.UI.Controls.Slicers.ISlicerRenderer SlicerRenderer { get; set; } = new PulseOffice.UI.Controls.Slicers.SlicerRenderer();

    public ICellOverflow Overflow { get; set; } = new CellOverflow();

    public ICellTextPlacement TextPlacement { get; set; } = new CellTextPlacement();

    public ISparklinePainter SparklinePainter { get; set; } = new SparklinePainter();

    public ICellTextComposer TextComposer { get; set; } = new CellTextComposer();

    public PulseOffice.Sheets.Formatting.ICellReading Reading { get; set; } = new PulseOffice.Sheets.Formatting.CellReading();

    public PulseOffice.Sheets.Formatting.ICellAsianText AsianText { get; set; } = new PulseOffice.Sheets.Formatting.CellAsianText();

    public Painting.IGridPaints Paints { get; set; } = new Painting.GridPaints();

    public Painting.ICellInk Ink { get; set; } = new Painting.CellInk(new PulseOffice.UI.Theming.WcagColorContrast());

    public ICellNavigator Navigator { get; set; } = new CellNavigator();

    public IAnnotatedSpanMapping AnnotatedSpans { get; set; } = new AnnotatedSpanMapping();
}
