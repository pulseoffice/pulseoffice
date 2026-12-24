using PulseOffice.Sheets.Pivot;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests;

public sealed class Round399OdsPivotParentTests
{
    [Fact]
    public void Percent_of_parent_row_total_crosses_ods_apart_from_percent_of_parent() =>
        Assert.Equal(ValueDisplayMode.PercentOfParentRow, Round264OdsPivotTests.Through(
            new PivotField { SourceName = "Amount", SourceColumnIndex = 2, Area = PivotArea.Value, DisplayMode = ValueDisplayMode.PercentOfParentRow }).DisplayMode);
}
