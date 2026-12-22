using System.Globalization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round338PivotTests
{
    private static readonly IPivotEngine Engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(),
        new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    private static readonly PivotLabels Labels = new("Grand total", "{0} total", "(blank)") { Culture = CultureInfo.InvariantCulture };

    private static Workbook Data()
    {
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        object[][] rows =
        [
            ["Region", "City", "Date", "Amount"],
            ["North", "Oslo", 46000.0, 10.0],
            ["North", "Bergen", 46001.0, 30.0],
            ["South", "Rome", 46002.0, 20.0],
        ];
        for (var r = 0; r < rows.Length; r++)
            for (var c = 0; c < 4; c++)
                sheet.SetValue(new CellAddress(r, c), rows[r][c] is double number ? CellValue.Number(number) : CellValue.Text((string)rows[r][c]));
        var date = workbook.Styles.Intern(CellStyle.Default with { NumberFormatId = 14 });
        for (var r = 1; r < rows.Length; r++) sheet.SetStyle(new CellAddress(r, 2), date);
        return workbook;
    }

    private static PivotField Field(string name, int column, PivotArea area, int order = 0) =>
        new() { SourceName = name, SourceColumnIndex = column, Area = area, AreaOrder = order };

    private static Worksheet Render(Workbook workbook, PivotLayout layout, PivotLabels labels, params PivotField[] fields)
    {
        var pivot = new PivotDefinition
        {
            Id = "p", Name = "P", SourceSheet = workbook.Sheets[0].Name,
            SourceRange = new CellRange(CellAddress.First, new CellAddress(3, 3)),
            DestinationSheet = "Out", Destination = CellAddress.First, Layout = layout, Fields = fields,
        };
        Assert.True(new PivotCoordinator(Engine, new PivotRenderer()).Apply(workbook, pivot, labels).Succeeded);
        return workbook.FindSheet("Out")!;
    }

    private static string Text(Worksheet sheet, int row, int column) => sheet.GetValue(new CellAddress(row, column)).ToString();

    [Fact]
    public void Compact_groups_show_their_subtotal_once_on_the_group_row()
    {
        var sheet = Render(Data(), PivotLayout.Compact, Labels, Field("Region", 0, PivotArea.Row), Field("City", 1, PivotArea.Row, 1), Field("Amount", 3, PivotArea.Value));

        Assert.Equal("North", Text(sheet, 1, 0));
        Assert.Equal(40, sheet.GetValue(new CellAddress(1, 1)).AsNumber());
        Assert.DoesNotContain(Enumerable.Range(0, 10).Select(row => Text(sheet, row, 0)), text => text == "North total");
    }

    [Fact]
    public void Compact_header_reads_row_labels_and_value_header_names_the_aggregation()
    {
        var labels = Labels with { AggregationNames = new Dictionary<PivotAggregation, string> { [PivotAggregation.Sum] = "Sum" } };
        var sheet = Render(Data(), PivotLayout.Compact, labels, Field("Region", 0, PivotArea.Row), Field("Amount", 3, PivotArea.Value));

        Assert.Equal("Row Labels", Text(sheet, 0, 0));
        Assert.Equal("Sum of Amount", Text(sheet, 0, 1));
    }

    [Fact]
    public void A_summed_date_column_is_not_shown_as_a_date_and_is_recognised_as_dates()
    {
        var workbook = Data();
        var sheet = Render(workbook, PivotLayout.Compact, Labels, Field("Region", 0, PivotArea.Row), Field("Date", 2, PivotArea.Value));

        Assert.Equal(0, workbook.Styles.Get(sheet.StyleIdAt(new CellAddress(1, 1))).NumberFormatId);
        var source = new RangePivotSource(workbook.Sheets[0], new CellRange(CellAddress.First, new CellAddress(3, 3)));
        Assert.True(source.IsDateColumn(2));
        Assert.False(source.IsDateColumn(3));
    }
}
