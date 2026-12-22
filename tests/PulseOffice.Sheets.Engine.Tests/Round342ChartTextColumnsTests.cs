using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class Round342ChartTextColumnsTests
{
    [Fact]
    public void A_second_text_column_is_a_label_lane_not_a_series()
    {
        var sheet = new Workbook().AddSheet("Data");
        string[] header = ["Name", "Region", "Qty"];
        for (var column = 0; column < 3; column++) sheet.SetValue(new CellAddress(0, column), CellValue.Text(header[column]));
        for (var row = 1; row <= 3; row++)
        {
            sheet.SetValue(new CellAddress(row, 0), CellValue.Text("n" + row));
            sheet.SetValue(new CellAddress(row, 1), CellValue.Text("r" + row));
            sheet.SetValue(new CellAddress(row, 2), CellValue.Number(row));
        }

        var layout = new ChartSelectionShape().Detect(sheet, new CellRange(new CellAddress(0, 0), new CellAddress(3, 2)));

        Assert.Equal(1, layout.LabelLanes);
        Assert.Equal(1, layout.SeriesCount);
    }
}
