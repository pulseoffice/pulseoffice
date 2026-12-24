using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public interface IChartDataExtractor
{
    ChartData Extract(Workbook workbook, ChartDefinition definition, bool visibleOnly = false);
}

public interface IChartSeriesNames
{
    string Fallback(int number);
}

public sealed class CanonicalSeriesNames : IChartSeriesNames
{
    public string Fallback(int number) =>
        "Series " + number.ToString(System.Globalization.CultureInfo.InvariantCulture);
}

public interface IChartCellText
{
    string Text(Workbook workbook, Cell cell);
}

public sealed class RawChartCellText : IChartCellText
{
    public string Text(Workbook workbook, Cell cell) => cell.Value.ToString();
}

public sealed class PresentedChartCellText(PulseOffice.Sheets.Formatting.ICellPresenter presenter) : IChartCellText
{
    private const double UnboundedWidth = 1000;

    public string Text(Workbook workbook, Cell cell)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(cell);
        return cell.Value.Kind == ValueKind.Text ? cell.Value.ToString() : presenter.Present(cell, workbook.Styles, workbook.NumberFormats, UnboundedWidth).Text;
    }
}

public sealed class ChartDataExtractor(IChartSeriesNames names, IChartCellText cells, ISelectionWorkArea workArea, IChartPalette palette, PulseOffice.Sheets.Styling.IWorkbookTheme? themes = null) : IChartDataExtractor
{
    private readonly PulseOffice.Sheets.Styling.IWorkbookTheme _themes = themes ?? new PulseOffice.Sheets.Styling.WorkbookTheme();

    public ChartDataExtractor(IChartSeriesNames names, IChartCellText cells, ISelectionWorkArea workArea) : this(names, cells, workArea, new ChartPalette())
    {
    }

    public ChartDataExtractor() : this(new CanonicalSeriesNames())
    {
    }

    public ChartDataExtractor(IChartSeriesNames names) : this(names, new RawChartCellText())
    {
    }

    public ChartDataExtractor(IChartSeriesNames names, IChartCellText cells) : this(names, cells, new SelectionWorkArea())
    {
    }

    private readonly SeriesLayout _columns = new ColumnSeriesLayout();
    private readonly SeriesLayout _rows = new RowSeriesLayout();
    private readonly ChartTableSources _tables = new();
    private readonly SeriesSourceReader _sources = new(new ChartSourceReferences(), names, cells, workArea);

    public ChartData Extract(Workbook workbook, ChartDefinition definition, bool visibleOnly = false)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(definition);
        if (_themes.Of(workbook) is not { IsNeutral: false } theme) return Labelled(workbook, definition, Read(workbook, definition, visibleOnly, palette));
        var colours = new ChartColourSet(theme.Accents);
        return Labelled(workbook, definition, Read(workbook, definition, visibleOnly, colours) with { Palette = colours });
    }

    private readonly ChartSourceReferences _labelReferences = new();

    private ChartData Labelled(Workbook workbook, ChartDefinition definition, ChartData data)
    {
        if (definition.SeriesFormats is not { } formats || !formats.Any(format => format?.LabelCells?.Reference is not null)) return data;
        return data with
        {
            LabelTexts = [.. formats.Select(format => format?.LabelCells?.Reference is { } reference && _labelReferences.Read(reference) is { } area
                && workbook.FindSheet(area.Sheet) is { } sheet
                    ? (IReadOnlyList<string>?)[.. Cells(area.Range).Select(address => cells.Text(workbook, sheet[address]))]
                    : null)],
        };
    }

    private IEnumerable<CellAddress> Cells(CellRange range)
    {
        const int MostLabels = 100_000;
        var count = 0;
        for (var row = range.Start.Row; row <= range.End.Row; row++)
            for (var column = range.Start.Column; column <= range.End.Column; column++)
            {
                if (++count > MostLabels) yield break;
                yield return new CellAddress(row, column);
            }
    }

    private ChartData Read(Workbook workbook, ChartDefinition definition, bool visibleOnly, IChartPalette palette)
    {
        if (definition.HasSeriesSources)
        {
            var data = _sources.Read(workbook, _tables.Flatten(definition, workbook), visibleOnly, palette);
            return _tables.MissingTables(definition, workbook) is { Count: > 0 } missing ? data with { MissingTables = missing } : data;
        }
        if (definition.InlineData is { } inline && string.IsNullOrEmpty(definition.SourceSheet)) return inline;
        if (workbook.FindSheet(definition.SourceSheet) is not { } sheet) return ChartData.Empty;
        if (!CellRange.TryParseA1(definition.SourceRange, out var whole)) return ChartData.Empty;
        if ((workArea.Bound(whole, null) ?? workArea.Bound(whole, sheet.UsedRange())) is not { } range) return ChartData.Empty;

        var layout = definition.SeriesInColumns ? _columns : _rows;
        return layout.Read(new SheetGrid(workbook, sheet, visibleOnly, cells), names, palette, range, layout.Fit(definition, range));
    }
}

internal sealed class ChartSourceFormats
{
    public string? Of(Workbook workbook, Worksheet sheet, CellAddress address)
    {
        if (sheet[address].Value.Kind != ValueKind.Number) return null;
        var id = sheet.ShownFormatIdAt(address, workbook.Styles);
        return id == 0 ? null : workbook.NumberFormats.CodeOf(id) is { Length: > 0 } code && !code.Equals("General", StringComparison.OrdinalIgnoreCase) ? code : null;
    }
}

internal sealed class SheetGrid(Workbook workbook, Worksheet sheet, bool visibleOnly, IChartCellText cells)
{
    public bool RowHidden(int row) => visibleOnly && sheet.Layout.IsRowHidden(row);

    public bool ColumnHidden(int column) => visibleOnly && sheet.Layout.IsColumnHidden(column);

    public string Text(int row, int column) => cells.Text(workbook, sheet[new CellAddress(row, column)]);

    public string? Format(int row, int column) => _formats.Of(workbook, sheet, new CellAddress(row, column));

    private readonly ChartSourceFormats _formats = new();

    public double Number(int row, int column)
    {
        var value = sheet[new CellAddress(row, column)].Value;
        return value.Kind == ValueKind.Number ? value.AsNumber() : double.NaN;
    }
}

internal abstract class SeriesLayout
{
    public ChartData Read(SheetGrid grid, IChartSeriesNames names, IChartPalette palette, CellRange range, ChartDefinition definition)
    {
        var firstValue = FirstValue(range, definition);
        var indices = Enumerable.Range(firstValue, Math.Max(0, LastValue(range) - firstValue + 1))
            .Where(index => !IndexHidden(grid, index)).ToList();
        var categories = indices.Select(index => Category(grid, range, definition, index, firstValue)).ToList();

        var series = new List<ChartSeries>();
        var firstSeries = FirstSeries(range, definition);
        for (var lane = firstSeries; lane <= LastSeries(range); lane++)
        {
            if (LaneHidden(grid, lane)) continue;
            var ordinal = lane - firstSeries;
            var values = indices.Select(index => Value(grid, lane, index)).ToList();
            var name = definition.ExplicitSeriesName(ordinal) ?? SeriesName(grid, range, definition, lane);

            series.Add(new ChartSeries(string.IsNullOrWhiteSpace(name) ? names.Fallback(ordinal + 1) : name, values)
            {
                ColorHex = definition.SeriesColor(ordinal, palette),
                FormatCode = indices.Select(index => Format(grid, lane, index)).FirstOrDefault(),
                Across = CategoriesFromCells(definition) && definition.IsScatterSeries(ordinal, LastSeries(range) - firstSeries + 1) ? Numbers(grid, range, indices) : null,
            });
        }

        var across = CategoriesFromCells(definition) && _lanes.Handles(definition.Type);
        return new ChartData(categories, series)
        {
            OrdinalCategories = !CategoriesFromCells(definition),
            XValues = across ? Numbers(grid, range, indices) : null,
            XFormatCode = across && indices.Count > 0 ? CategoryFormat(grid, range, indices[0]) : null,
        }.WithCategoryLevels(definition.CategoryLevels);
    }

    private readonly XyChartLanes _lanes = new();

    private IReadOnlyList<double> Numbers(SheetGrid grid, CellRange range, IReadOnlyList<int> indices) =>
        [.. indices.Select(index => CategoryNumber(grid, range, index))];

    protected abstract string? CategoryFormat(SheetGrid grid, CellRange range, int index);

    protected abstract string? Format(SheetGrid grid, int lane, int index);

    protected abstract double CategoryNumber(SheetGrid grid, CellRange range, int index);

    public abstract ChartDefinition Fit(ChartDefinition definition, CellRange range);

    protected abstract bool CategoriesFromCells(ChartDefinition definition);

    protected string Ordinal(int index, int first) =>
        (index - first + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);

    protected abstract int FirstValue(CellRange range, ChartDefinition definition);
    protected abstract int LastValue(CellRange range);
    protected abstract int FirstSeries(CellRange range, ChartDefinition definition);
    protected abstract int LastSeries(CellRange range);
    protected abstract bool IndexHidden(SheetGrid grid, int index);
    protected abstract bool LaneHidden(SheetGrid grid, int lane);
    protected abstract double Value(SheetGrid grid, int lane, int index);
    protected abstract string Category(SheetGrid grid, CellRange range, ChartDefinition definition, int index, int first);
    protected abstract string SeriesName(SheetGrid grid, CellRange range, ChartDefinition definition, int lane);
}

internal sealed class ColumnSeriesLayout : SeriesLayout
{
    public override ChartDefinition Fit(ChartDefinition definition, CellRange range) =>
        definition.FirstColumnIsCategory && range.ColumnCount < 2 ? definition with { FirstColumnIsCategory = false } : definition;

    protected override int FirstValue(CellRange range, ChartDefinition definition) => range.Start.Row + (definition.FirstRowIsHeader ? 1 : 0);
    protected override int LastValue(CellRange range) => range.End.Row;
    protected override int FirstSeries(CellRange range, ChartDefinition definition) => range.Start.Column + (definition.FirstColumnIsCategory ? 1 : 0);
    protected override int LastSeries(CellRange range) => range.End.Column;
    protected override bool IndexHidden(SheetGrid grid, int index) => grid.RowHidden(index);
    protected override bool LaneHidden(SheetGrid grid, int lane) => grid.ColumnHidden(lane);
    protected override double Value(SheetGrid grid, int lane, int index) => grid.Number(index, lane);

    protected override bool CategoriesFromCells(ChartDefinition definition) => definition.FirstColumnIsCategory;

    protected override double CategoryNumber(SheetGrid grid, CellRange range, int index) => grid.Number(index, range.Start.Column);

    protected override string? CategoryFormat(SheetGrid grid, CellRange range, int index) => grid.Format(index, range.Start.Column);

    protected override string? Format(SheetGrid grid, int lane, int index) => grid.Format(index, lane);

    protected override string Category(SheetGrid grid, CellRange range, ChartDefinition definition, int index, int first) =>
        definition.FirstColumnIsCategory ? grid.Text(index, range.Start.Column) : Ordinal(index, first);

    protected override string SeriesName(SheetGrid grid, CellRange range, ChartDefinition definition, int lane) =>
        definition.FirstRowIsHeader ? grid.Text(range.Start.Row, lane) : CellAddress.ColumnName(lane);
}

internal sealed class RowSeriesLayout : SeriesLayout
{
    public override ChartDefinition Fit(ChartDefinition definition, CellRange range) =>
        definition.FirstRowIsHeader && range.RowCount < 2 ? definition with { FirstRowIsHeader = false } : definition;

    protected override int FirstValue(CellRange range, ChartDefinition definition) => range.Start.Column + (definition.FirstColumnIsCategory ? 1 : 0);
    protected override int LastValue(CellRange range) => range.End.Column;
    protected override int FirstSeries(CellRange range, ChartDefinition definition) => range.Start.Row + (definition.FirstRowIsHeader ? 1 : 0);
    protected override int LastSeries(CellRange range) => range.End.Row;
    protected override bool IndexHidden(SheetGrid grid, int index) => grid.ColumnHidden(index);
    protected override bool LaneHidden(SheetGrid grid, int lane) => grid.RowHidden(lane);
    protected override double Value(SheetGrid grid, int lane, int index) => grid.Number(lane, index);

    protected override bool CategoriesFromCells(ChartDefinition definition) => definition.FirstRowIsHeader;

    protected override double CategoryNumber(SheetGrid grid, CellRange range, int index) => grid.Number(range.Start.Row, index);

    protected override string? CategoryFormat(SheetGrid grid, CellRange range, int index) => grid.Format(range.Start.Row, index);

    protected override string? Format(SheetGrid grid, int lane, int index) => grid.Format(lane, index);

    protected override string Category(SheetGrid grid, CellRange range, ChartDefinition definition, int index, int first) =>
        definition.FirstRowIsHeader ? grid.Text(range.Start.Row, index) : Ordinal(index, first);

    protected override string SeriesName(SheetGrid grid, CellRange range, ChartDefinition definition, int lane) =>
        definition.FirstColumnIsCategory
            ? grid.Text(lane, range.Start.Column)
            : (lane + 1).ToString(System.Globalization.CultureInfo.CurrentCulture);
}
