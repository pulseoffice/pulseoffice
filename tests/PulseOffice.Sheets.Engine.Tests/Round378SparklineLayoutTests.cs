using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round378SparklineLayoutTests
{
    private readonly SparklineGroups _groups = new(new SheetRangeReferences());

    private static CellRange Range(int row, int column, int lastRow, int lastColumn) =>
        new(new CellAddress(row, column), new CellAddress(lastRow, lastColumn));

    [Fact]
    public void One_column_of_data_into_one_cell_is_one_sparkline_over_all_values()
    {
        var workbook = Workbook.CreateDefault();
        for (var row = 0; row < 4; row++) workbook.Sheets[0].SetValue(new CellAddress(row, 0), CellValue.Number(row + 1));

        var group = _groups.Lay(workbook, new SparklineLayoutRequest(
            0, new SheetRangeReference(0, Range(0, 0, 3, 0)), Range(0, 2, 0, 2), null, new SparklineGroup { Id = "g", Sparklines = [] }));

        var line = Assert.Single(group!.Sparklines);
        Assert.Equal(new CellAddress(0, 2), line.Cell);
        Assert.Equal(Range(0, 0, 3, 0), line.Source);
    }
}
