using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Pivot.Tests;

public sealed class Round399PivotGroupBoundsTests
{
    private sealed class Table(int[] values) : IPivotSource
    {
        public IReadOnlyList<string> Headers { get; } = ["Score", "Count"];

        public int RowCount => values.Length;

        public CellValue ValueAt(int row, int column) => CellValue.Number(column == 0 ? values[row] : 1);
    }

    private static readonly IPivotEngine Engine = new PivotEngine(new PivotAggregator(), new PivotGrouping(), new PivotFormulas(new PulseOffice.Sheets.Engine.Parsing.FormulaParser()));

    [Fact]
    public void Fixed_bounds_bin_from_the_start_and_collect_the_rest_in_catch_all_items()
    {
        var table = Engine.Build(new PivotDefinition
        {
            Id = "p",
            Name = "P",
            SourceSheet = "Data",
            SourceRange = new CellRange(CellAddress.First, new CellAddress(5, 1)),
            DestinationSheet = "Pivot",
            Destination = CellAddress.First,
            ShowGrandTotalRows = false,
            Fields =
            [
                new() { SourceName = "Score", SourceColumnIndex = 0, Area = PivotArea.Row, NumericGroupInterval = 10, GroupBounds = new PivotGroupBounds(5, 25) },
                new() { SourceName = "Count", SourceColumnIndex = 1, Area = PivotArea.Value },
            ],
        }, new Table([-3, 7, 14, 24, 90]));

        Assert.Equal(["<5", "5-15", "15-25", ">25"], table.Rows.Select(node => node.Label));
        Assert.Equal(2, table.Value(1, 0).AsNumber());
    }
}
