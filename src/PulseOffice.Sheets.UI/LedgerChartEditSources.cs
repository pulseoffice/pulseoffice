using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls.Charts;

namespace PulseOffice.Sheets.UI;

public interface ILedgerChartEditSources
{
    ChartEditSource For(Workbook workbook, ChartDefinition chart, int sheetIndex);
}

public sealed class LedgerChartEditSources(
    IChartSettingsMapper chartSettings,
    IChartDataExtractor chartData,
    Dialogs.ISheetReferenceSources referenceSources,
    IChartSourceLayout? sourceLayout = null,
    PulseOffice.Sheets.Formatting.ISpreadsheetLocale? locale = null,
    IChartTableSources? tableSources = null) : ILedgerChartEditSources
{
    private readonly IChartSourceLayout _sourceLayout = sourceLayout ?? new ChartSourceLayout();
    private readonly PulseOffice.Sheets.Formatting.ISpreadsheetLocale _locale = locale ?? new PulseOffice.Sheets.Formatting.SystemSpreadsheetLocale();
    private readonly ChartSourceReferences _references = new();
    private readonly SheetReferenceText _text = new();
    private readonly IChartTableSources _tableSources = tableSources ?? new ChartTableSources();

    public ChartEditSource For(Workbook workbook, ChartDefinition chart, int sheetIndex) => new()
    {
        Culture = _locale.Culture,
        Data = definition => chartData.Extract(workbook, definition),
        RangeValidator = text => SourceReference(workbook, text) is not null,
        ShownRange = shown => ShownRange(workbook, shown, sheetIndex),
        Settle = edited => Settled(workbook, edited),
        RangePicker = referenceSources.Picker(Dialogs.ReferenceShape.Range),
        SeriesRanges = new ChartSeriesRangeEditing(
            settings => _sourceLayout.Expand(chartSettings.Apply(chart, settings with { SeriesSources = null })),
            text => SeriesReference(workbook, chart, sheetIndex, text),
            referenceSources.Picker(Dialogs.ReferenceShape.Range),
            new ChartSeriesTables(
                () => [.. _tableSources.Tables(workbook).Select(table => new ChartTableChoice(table.Name, table.Columns))],
                text => _tableSources.Describe(text) is { } described ? new ChartTableColumn(described.Table, described.Column) : null,
                _tableSources.Reference),
            _text.Displayed),
    };

    private string? ShownRange(Workbook workbook, ChartDefinition chart, int sheetIndex) =>
        !string.IsNullOrEmpty(chart.SourceSheet) && workbook.FindSheet(chart.SourceSheet) is { } source
            && workbook.IndexOf(source) != sheetIndex && CellRange.TryParseA1(chart.SourceRange, out var range)
            ? _text.Displayed(_references.Write(source.Name, range))
            : chart.SourceRange;

    private ChartDefinition Settled(Workbook workbook, ChartDefinition chart) =>
        SourceReference(workbook, chart.SourceRange) is { Sheet: { } sheet } reference
            ? chart with { SourceSheet = sheet, SourceRange = reference.Range.ToString() }
            : chart;

    private (string? Sheet, CellRange Range)? SourceReference(Workbook workbook, string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var split = _text.Split(text.Trim().TrimStart('='));
        if (!CellRange.TryParseA1(split.Local, out var range)) return null;
        if (split.Sheet is null) return (null, range);
        return workbook.FindSheet(split.Sheet) is { } found ? (found.Name, range) : null;
    }

    private string? SeriesReference(Workbook workbook, ChartDefinition chart, int sheetIndex, string text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        if (_tableSources.Describe(text) is { } table)
            return workbook.DatabaseRanges.Find(table.Table) is not null ? text.Trim().TrimStart('=') : null;
        var split = _text.Split(text);
        var sheet = split.Sheet ?? (string.IsNullOrEmpty(chart.SourceSheet) ? workbook.Sheets[Math.Clamp(sheetIndex, 0, workbook.Sheets.Count - 1)].Name : chart.SourceSheet);
        return workbook.FindSheet(sheet) is { } found && CellRange.TryParseA1(split.Local, out var range)
            ? _references.Write(found.Name, range)
            : null;
    }
}
