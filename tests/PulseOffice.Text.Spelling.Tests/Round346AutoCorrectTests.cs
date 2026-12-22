using PulseOffice.Text.Spelling;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class Round346AutoCorrectTests
{
    private static readonly AutoCorrect Corrector = new(new AutoCorrectFixture().Table, new WordTokenizer());

    private static readonly AutoCorrectOptions English = AutoCorrectOptions.Default with
    {
        Language = "en",
        SmartQuotes = false,
        CapitaliseFirstLetter = false,
    };

    [Theory]
    [InlineData("red,001,1/2/2024")]
    [InlineData("blue,12,3/4/2024")]
    [InlineData("11/2")]
    [InlineData("1/2.5")]
    public void A_fraction_inside_a_number_stays_as_typed(string text) =>
        Assert.Equal(text, Corrector.Apply(text, English));

    [Fact]
    public void A_fraction_on_its_own_still_becomes_the_symbol() =>
        Assert.Equal("add ½ cup", Corrector.Apply("add 1/2 cup", English));
}
