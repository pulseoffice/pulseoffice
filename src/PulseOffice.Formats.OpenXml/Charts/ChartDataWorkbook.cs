using System.Globalization;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using C = DocumentFormat.OpenXml.Drawing.Charts;
using S = DocumentFormat.OpenXml.Spreadsheet;

namespace PulseOffice.Formats.OpenXml;

internal sealed class ChartDataWorkbook(IOpenXmlCharacterGuard characters)
{
    private readonly IOpenXmlCharacterGuard _characters = characters;

    public const string SheetName = "Sheet1";

    private static readonly HashSet<ChartType> CategoryTypes =
    [
        ChartType.Column, ChartType.StackedColumn, ChartType.PercentStackedColumn, ChartType.ColumnLine,
        ChartType.Bar, ChartType.StackedBar, ChartType.PercentStackedBar,
        ChartType.Line, ChartType.SmoothLine, ChartType.SteppedLine, ChartType.StackedLine, ChartType.PercentStackedLine,
        ChartType.Area, ChartType.StackedArea, ChartType.PercentStackedArea,
        ChartType.Pie, ChartType.Doughnut, ChartType.ExplodedPie, ChartType.PieOfPie, ChartType.BarOfPie,
        ChartType.Radar, ChartType.FilledRadar,
    ];

    public bool Accepts(ChartDefinition chart, ChartData data) =>
        CategoryTypes.Contains(chart.Type) && !data.HasCategoryLevels && data.Series.Count > 0;

    public void Attach(ChartPart chartPart, ChartData data)
    {
        var embedded = chartPart.AddEmbeddedPackagePart(EmbeddedPackagePartType.Xlsx);
        using (var stream = embedded.GetStream(FileMode.Create)) Write(stream, data);
        var external = new C.ExternalData { Id = chartPart.GetIdOfPart(embedded), AutoUpdate = new C.AutoUpdate { Val = false } };
        var space = chartPart.ChartSpace!;
        OpenXmlElement? after = (OpenXmlElement?)space.GetFirstChild<C.PrintSettings>() ?? (OpenXmlElement?)space.GetFirstChild<C.UserShapesReference>() ?? space.GetFirstChild<C.ExtensionList>();
        if (after is not null) space.InsertBefore(external, after);
        else space.Append(external);
    }

    private void Write(Stream stream, ChartData data)
    {
        using var document = DocumentFormat.OpenXml.Packaging.SpreadsheetDocument.Create(stream, SpreadsheetDocumentType.Workbook);
        _characters.Watch(document);
        var workbook = document.AddWorkbookPart();
        var sheetPart = workbook.AddNewPart<WorksheetPart>();
        var rows = new S.SheetData();
        var header = new S.Row { RowIndex = 1u };
        header.Append(Text(0, 0, string.Empty));
        for (var series = 0; series < data.Series.Count; series++) header.Append(Text(0, series + 1, data.Series[series].Name));
        rows.Append(header);
        var count = Math.Max(data.Categories.Count, data.Series.Max(series => series.Values.Count));
        for (var point = 0; point < count; point++)
        {
            var row = new S.Row { RowIndex = (uint)(point + 2) };
            row.Append(Text(point + 1, 0, point < data.Categories.Count ? data.Categories[point] : string.Empty));
            for (var series = 0; series < data.Series.Count; series++)
                if (point < data.Series[series].Values.Count && double.IsFinite(data.Series[series].Values[point]))
                    row.Append(new S.Cell
                    {
                        CellReference = new CellAddress(point + 1, series + 1).ToA1(false, false),
                        CellValue = new S.CellValue(data.Series[series].Values[point].ToString(CultureInfo.InvariantCulture)),
                    });
            rows.Append(row);
        }
        sheetPart.Worksheet = new S.Worksheet(rows);
        workbook.Workbook = new S.Workbook(new S.Sheets(new S.Sheet { Name = SheetName, SheetId = 1u, Id = workbook.GetIdOfPart(sheetPart) }));
    }

    private static S.Cell Text(int row, int column, string value) => new()
    {
        CellReference = new CellAddress(row, column).ToA1(false, false),
        DataType = S.CellValues.InlineString,
        InlineString = new S.InlineString(new S.Text(value) { Space = SpaceProcessingModeValues.Preserve }),
    };
}

internal sealed class WorkbookSeriesSource(ChartData data, ChartDefinition definition) : ISeriesSource
{
    private readonly LiteralSeriesSource _literals = new();
    private readonly OoxmlCategoryLevels _levels = new();

    private int Last => Math.Max(data.Categories.Count, data.Series.Max(series => series.Values.Count));

    public OpenXmlElement Name(int index, string name) => definition.ExplicitSeriesName(index) is not null
        ? _literals.Name(index, name)
        : new C.SeriesText(new C.StringReference
    {
        Formula = new C.Formula($"{ChartDataWorkbook.SheetName}!{new CellAddress(0, index + 1).ToA1(true, true)}"),
        StringCache = new C.StringCache(new C.PointCount { Val = 1u }, new C.StringPoint(new C.NumericValue(name)) { Index = 0u }),
    });

    public OpenXmlElement Categories(ChartData chartData) => _levels.Referenced(Reference(1, Last, 0), chartData);

    public OpenXmlElement Across(int index, IReadOnlyList<double> values) => new LiteralSeriesSource().Across(index, values);

    public OpenXmlElement Values(int index, ChartSeries series)
    {
        var values = series.Values;
        var cache = new C.NumberingCache(new C.FormatCode(series.FormatCode ?? "General"), new C.PointCount { Val = (uint)values.Count });
        for (var i = 0; i < values.Count; i++)
            if (double.IsFinite(values[i]))
                cache.AppendChild(new C.NumericPoint(new C.NumericValue(values[i].ToString(CultureInfo.InvariantCulture))) { Index = (uint)i });
        return new C.Values(new C.NumberReference { Formula = new C.Formula(Reference(1, Last, index + 1)), NumberingCache = cache });
    }

    private string Reference(int top, int bottom, int column) =>
        $"{ChartDataWorkbook.SheetName}!{new CellAddress(top, column).ToA1(true, true)}:{new CellAddress(Math.Max(top, bottom), column).ToA1(true, true)}";
}
