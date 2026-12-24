using PulseOffice.Sheets.Pivot;
using PivotArea = PulseOffice.Sheets.Pivot.PivotArea;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round399XlsxPivotParentTests
{
    [Theory]
    [InlineData(ValueDisplayMode.PercentOfParent)]
    [InlineData(ValueDisplayMode.PercentOfParentRow)]
    public void Parent_percentages_and_their_base_field_cross_xlsx_as_distinct_modes(ValueDisplayMode mode)
    {
        var read = Round264XlsxPivotTests.Through(Round264XlsxPivotTests.Pivoted(
            new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value, DisplayMode = mode, BaseField = "Region" }));

        Assert.Equal(mode, read.DisplayMode);
        Assert.Equal("Region", read.BaseField);
    }
}
