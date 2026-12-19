using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Sheets.Engine.Tests;

public sealed class QueueL1TextToColumnsTests
{
    private static readonly CellRange A1 = new(new CellAddress(0, 0), new CellAddress(0, 0));

    [Fact]
    public void Fixed_width_splits_at_the_breaks_and_column_types_shape_the_values()
    {
        var sheet = Workbook.CreateDefault().Sheets[0];
        sheet.SetValue(new CellAddress(0, 0), CellValue.Text("00042XX2026-03-05"));

        var plan = new TextToColumns(new PulseOffice.Foundation.Text.DelimitedText()).Plan(sheet, new TextToColumnsRequest(A1)
        {
            FixedBreaks = [5, 7],
            ColumnTypes = [SplitColumnType.Text, SplitColumnType.Skip, SplitColumnType.Date],
        });

        Assert.Equal("00042", plan.Values[new CellAddress(0, 0)].AsText());
        Assert.Equal(ValueKind.Number, plan.Values[new CellAddress(0, 1)].Kind);
        Assert.Equal(new CellAddress(0, 1), Assert.Single(plan.Dates));
        Assert.Equal(2, plan.WidestRow);
    }
}
