using System.Globalization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round340PercentTextTests
{
    [Theory]
    [InlineData("en-US", "125%")]
    [InlineData("de-DE", "125 %")]
    [InlineData("fr-FR", "125 %")]
    public void Percentages_follow_the_interface_culture(string culture, string expected) =>
        Assert.Equal(expected, PercentText.Of(124.6, CultureInfo.GetCultureInfo(culture)).Replace('\u00A0', ' ').Replace('\u202F', ' '));
}
