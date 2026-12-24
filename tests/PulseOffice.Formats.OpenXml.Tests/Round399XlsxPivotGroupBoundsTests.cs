using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round399XlsxPivotGroupBoundsTests
{
    [Fact]
    public void Fixed_numeric_group_bounds_cross_xlsx()
    {
        var workbook = Round264XlsxPivotTests.Pivoted(new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value });
        var pivot = workbook.Pivots[0];
        workbook.Pivots[0] = pivot with
        {
            Fields = [.. pivot.Fields.Select(field => field.SourceName == "Year" ? field with { NumericGroupInterval = 5, GroupBounds = new PivotGroupBounds(2000, null) } : field)],
        };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;

        var year = Assert.Single(new XlsxReader().Read(stream).Value!.Pivots).In(PivotArea.Row).Single(field => field.SourceName == "Year");
        Assert.Equal(5, year.NumericGroupInterval);
        Assert.Equal(new PivotGroupBounds(2000, null), year.GroupBounds);
    }
}
