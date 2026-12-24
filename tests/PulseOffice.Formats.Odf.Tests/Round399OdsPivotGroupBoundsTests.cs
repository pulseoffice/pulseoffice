using PulseOffice.Sheets.Pivot;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round399OdsPivotGroupBoundsTests
{
    private static PivotField RowRead(PivotField year)
    {
        var workbook = Round399OdsPivotDataLayoutTests.TwoValues(PivotValuesAxis.Column, null);
        var pivot = workbook.Pivots[0];
        workbook.Pivots[0] = pivot with { Fields = [.. pivot.Fields.Select(field => field.SourceName == "Year" ? year : field)] };
        using var stream = new MemoryStream();
        new OdsWriter().Write(workbook, stream);
        stream.Position = 0;
        return Assert.Single(new OdsReader().Read(stream).Value!.Pivots).In(PivotArea.Row).Single(field => field.SourceName == "Year");
    }

    [Fact]
    public void Fixed_numeric_group_bounds_cross_ods()
    {
        var read = RowRead(new PivotField { SourceName = "Year", SourceColumnIndex = 1, Area = PivotArea.Row, AreaOrder = 1, NumericGroupInterval = 5, GroupBounds = new PivotGroupBounds(2000, 2030) });

        Assert.Equal(new PivotGroupBounds(2000, 2030), read.GroupBounds);
    }

    [Fact]
    public void Fixed_date_group_bounds_cross_ods()
    {
        var read = RowRead(new PivotField { SourceName = "Year", SourceColumnIndex = 1, Area = PivotArea.Row, AreaOrder = 1, DateGrouping = DateGrouping.Months, DatePartOnly = true, GroupBounds = new PivotGroupBounds(45658, null) });

        Assert.Equal(new PivotGroupBounds(45658, null), read.GroupBounds);
    }
}
