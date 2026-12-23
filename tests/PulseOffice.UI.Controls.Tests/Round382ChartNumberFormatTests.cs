using System.Globalization;
using PulseOffice.UI.Controls.Charts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round382ChartNumberFormatTests
{
    private static readonly CultureInfo Italian = CultureInfo.GetCultureInfo("it-IT");

    private readonly ChartNumberFormats _formats = new();

    [Fact]
    public void Chart_codes_are_spreadsheet_codes_rendered_in_the_culture()
    {
        var text = new ChartText(Italian, null, _formats);

        Assert.Equal("7,5", text.Formatted(7.5, "0.0"));
        Assert.Equal("1.234,5", text.Formatted(1234.5, "#,##0.0"));
        Assert.Equal("5", text.Formatted(5, "[Red]0"));
    }

    [Fact]
    public void A_typed_code_is_stored_canonical_and_shown_localized()
    {
        Assert.Equal("0.0", _formats.Canonical("0,0", Italian));
        Assert.Equal("0,0", _formats.Shown("0.0", Italian));
    }
}
