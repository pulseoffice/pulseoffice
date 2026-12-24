using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round399PivotParentTests
{
    private sealed class Table(object[][] rows) : IPivotSource
    {
        public IReadOnlyList<string> Headers { get; } = ["Region", "City", "Year", "Amount"];

        public int RowCount => rows.Length;

        public CellValue ValueAt(int row, int column) => rows[row][column] switch
        {
            int number => CellValue.Number(number),
            var text => CellValue.Text(text.ToString()!),
        };
    }

    private static readonly IPivotEngine Engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    private static readonly Table Sales = new(
    [
        ["North", "A", 2023, 10],
        ["North", "A", 2024, 30],
        ["North", "B", 2023, 60],
        ["South", "C", 2023, 20],
    ]);

    private static PivotTable Build(ValueDisplayMode mode, string? baseField) => Engine.Build(new PivotDefinition
    {
        Id = "p",
        Name = "P",
        SourceSheet = "Data",
        SourceRange = new CellRange(CellAddress.First, new CellAddress(4, 3)),
        DestinationSheet = "Pivot",
        Destination = CellAddress.First,
        Fields =
        [
            new() { SourceName = "Region", SourceColumnIndex = 0, Area = PivotArea.Row },
            new() { SourceName = "City", SourceColumnIndex = 1, Area = PivotArea.Row, AreaOrder = 1 },
            new() { SourceName = "Year", SourceColumnIndex = 2, Area = PivotArea.Row, AreaOrder = 2 },
            new() { SourceName = "Amount", SourceColumnIndex = 3, Area = PivotArea.Value, DisplayMode = mode, BaseField = baseField },
        ],
    }, Sales);

    private static double? ValueOf(PivotTable table, params string[] path)
    {
        var row = table.Rows.ToList().FindIndex(node => node.Kind == PivotNodeKind.Item && node.Path.SequenceEqual(path));
        var value = table.Value(row, 0);
        return value.IsNumeric ? value.AsNumber() : null;
    }

    [Theory]
    [InlineData("Region", 0.1)]
    [InlineData("City", 0.25)]
    [InlineData("Year", 1.0)]
    public void Percent_of_parent_total_divides_by_the_item_of_the_base_field(string baseField, double expected) =>
        Assert.Equal(expected, ValueOf(Build(ValueDisplayMode.PercentOfParent, baseField), "North", "A", "2023"));

    [Fact]
    public void Percent_of_parent_row_total_divides_by_the_immediate_parent() =>
        Assert.Equal(0.25, ValueOf(Build(ValueDisplayMode.PercentOfParentRow, "Region"), "North", "A", "2023"));
}
