using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.UI.GridParts.Painting;
using Xunit;

namespace PulseOffice.Sheets.UI.Tests;

public sealed class Round350CellHashRuleTests
{
    [Fact]
    public void A_logical_value_too_wide_for_its_column_becomes_hashes_unless_aligned_by_hand()
    {
        var rule = new CellHashRule();
        var logical = new FormattedCell("VERDADERO", null, false) { CentredInGeneral = true };

        Assert.True(rule.ShowsHashesWhenWide(logical, CellStyle.Default, alignRight: false));
        Assert.False(rule.ShowsHashesWhenWide(logical, CellStyle.Default with { Horizontal = CellHorizontalAlignment.Left }, alignRight: false));
        Assert.False(rule.ShowsHashesWhenWide(new FormattedCell("text", null, false), CellStyle.Default, alignRight: false));
    }
}
