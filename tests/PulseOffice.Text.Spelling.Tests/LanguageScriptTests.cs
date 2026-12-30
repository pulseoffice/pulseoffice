using PulseOffice.Text.Spelling.Dictionaries;
using Xunit;

namespace PulseOffice.Text.Spelling.Tests;

public sealed class LanguageScriptTests
{
    [Theory]
    [InlineData("sr-Latn-RS", "sr_RS", false)]
    [InlineData("sr-Cyrl-RS", "sr_RS", true)]
    [InlineData("sr-Latn-RS", "sr_Latn_RS", true)]
    [InlineData("sr-RS", "sr_Latn_RS", false)]
    [InlineData("bs-Latn-BA", "bs_BA", true)]
    [InlineData("az-Latn-AZ", "az", true)]
    [InlineData("uz-Latn-UZ", "uz_UZ", true)]
    [InlineData("uz-Latn-UZ", "uz_Cyrl_UZ", false)]
    [InlineData("zh-Hant", "zh_TW", true)]
    [InlineData("zh-Hant", "zh_CN", false)]
    [InlineData("en-GB", "en_US", false)]
    public void A_dictionary_serves_only_the_script_it_is_written_in(string asked, string dictionary, bool serves) =>
        Assert.Equal(serves, LanguageTag.Parse(dictionary).Matches(LanguageTag.Parse(asked)));

    [Fact]
    public void A_dictionary_code_keeps_its_script() => Assert.Equal("sr-Latn-RS", new DictionaryCodes().Language("sr-Latn-RS").Canonical);
}
