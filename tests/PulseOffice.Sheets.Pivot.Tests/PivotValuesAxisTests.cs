using PulseOffice.Charts;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class PivotValuesAxisTests
{
    private static readonly PivotEngine Engine = new(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    private static Workbook Book()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("Data");
        object[][] rows = [["Region", "City", "Amount"], ["North", "A", 10], ["North", "B", 30], ["South", "C", 20]];
        for (var row = 0; row < rows.Length; row++)
            for (var column = 0; column < 3; column++)
                sheet.SetValue(new CellAddress(row, column), rows[row][column] is int number ? CellValue.Number(number) : CellValue.Text((string)rows[row][column]));
        return workbook;
    }

    private static PivotDefinition Definition(int? position, PivotValuesAxis axis = PivotValuesAxis.Row, PivotArea city = PivotArea.Row, PivotLayout layout = PivotLayout.Compact) => new()
    {
        Id = "p", Name = "P", SourceSheet = "Data", SourceRange = new CellRange(CellAddress.First, new CellAddress(3, 2)),
        DestinationSheet = "Pivot", Destination = CellAddress.First, ValuesAxis = axis, ValuesPosition = position, Layout = layout,
        Fields =
        [
            new() { SourceName = "Region", SourceColumnIndex = 0, Area = axis == PivotValuesAxis.Row ? PivotArea.Row : PivotArea.Column },
            new() { SourceName = "City", SourceColumnIndex = 1, Area = city, AreaOrder = 1 },
            new() { SourceName = "Amount", DisplayName = "Total", SourceColumnIndex = 2, Area = PivotArea.Value },
            new() { SourceName = "Amount", DisplayName = "Count", SourceColumnIndex = 2, Area = PivotArea.Value, AreaOrder = 1, Aggregation = PivotAggregation.Count },
        ],
    };

    private static (Workbook Workbook, List<string> Lines) Shown(PivotDefinition definition, Workbook? workbook = null)
    {
        workbook ??= Book();
        var applied = new PivotCoordinator(Engine, new PivotRenderer()).Apply(workbook, definition, new PivotLabels("All", "Sum {0}"));
        Assert.True(applied.Succeeded, string.Join("; ", applied.Diagnostics));
        var sheet = workbook.FindSheet("Pivot")!;
        return (workbook, [.. Enumerable.Range(0, applied.Value.End.Row + 1).Select(row => string.Join("|", Enumerable.Range(0, applied.Value.End.Column + 1)
            .Select(column => sheet.GetValue(new CellAddress(row, column)).ToString())))]);
    }

    [Fact]
    public void Innermost_values_stand_under_every_item_and_total() => Assert.Equal(
    [
        "Row Labels|All", "North|", "Total|40", "Count|2", "South|", "Total|20", "Count|1", "All · Total|60", "All · Count|3",
    ], Shown(Definition(null, city: PivotArea.Unused)).Lines);

    [Fact]
    public void Outermost_values_hold_the_whole_table_once_each() => Assert.Equal(
    [
        "Row Labels|All", "Total|", "North|40", "South|20", "Count|", "North|2", "South|1", "All · Total|60", "All · Count|3",
    ], Shown(Definition(0, city: PivotArea.Unused)).Lines);

    [Fact]
    public void Values_between_two_fields_total_the_outer_item_once_each() => Assert.Equal(
    [
        "Row Labels|All",
        "North|", "Total|", "A|10", "B|30", "Count|", "A|1", "B|1", "Sum North · Total|40", "Sum North · Count|2",
        "South|", "Total|", "C|20", "Count|", "C|1", "Sum South · Total|20", "Sum South · Count|1",
        "All · Total|60", "All · Count|3",
    ], Shown(Definition(1)).Lines);

    [Fact]
    public void The_tabular_layout_gives_the_values_a_column_of_their_own() => Assert.Equal(
        ["Region|Values|City|All", "North|Total|A|10", "||B|30", "|Count|A|1"],
        Shown(Definition(1, layout: PivotLayout.Tabular)).Lines.Take(4));

    [Fact]
    public void Values_before_a_column_field_group_the_columns() => Assert.Equal(
        ["Values|Column Labels||||", "|Total|Total|Count|Count|All · Total|All · Count"],
        Shown(Definition(0, PivotValuesAxis.Column, PivotArea.Unused)).Lines.Take(2).Select(line => line.Replace("Labels|||||", "Labels||||", StringComparison.Ordinal)));

    [Fact]
    public void Lookups_and_charts_follow_values_on_rows()
    {
        var (workbook, _) = Shown(Definition(1));
        var pivot = workbook.Pivots[0];

        var found = new PivotDataLookup(workbook, Engine, new PivotLabels("All", "Sum {0}")).Lookup(1, CellAddress.First, "Count", [("Region", "North")]);
        var chart = new PivotChartLinks().Derive(new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = "", SourceRange = "" }, pivot, Engine.Build(pivot, new RangePivotSource(workbook.Sheets[0], pivot.SourceRange)));

        Assert.Equal(2, found!.Value.AsNumber());
        var series = Assert.Single(chart.SeriesSources!);
        Assert.Contains("B4:B5", series.Values!.Replace("$", string.Empty, StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void Selecting_a_value_line_offers_no_items_to_group()
    {
        var (workbook, _) = Shown(Definition(1));
        var grouping = new PivotItemGrouping(Engine, new PivotCoordinator(Engine, new PivotRenderer()));

        Assert.Null(grouping.SelectedItems(workbook, "Pivot", [CellRange.Single(new CellAddress(2, 0))]));
        Assert.Equal(["A"], grouping.SelectedItems(workbook, "Pivot", [CellRange.Single(new CellAddress(3, 0))])!.Keys);
    }
}
