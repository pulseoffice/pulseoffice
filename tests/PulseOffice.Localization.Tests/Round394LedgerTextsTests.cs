using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round394LedgerTextsTests
{
    [Theory]
    [InlineData("it", "cerchia")]
    [InlineData("en", "circle")]
    public void Marking_invalid_data_is_found_by_circling(UiLanguage language, string word)
    {
        Assert.Contains(word, new TextCatalog(language)["command.ledger.trace.markInvalid.keywords"], StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Stop_if_true_and_reversed_icons_say_they_are_kept_in_an_extension_in_every_language()
    {
        foreach (var language in new InterfaceLanguages().Offered.Select(offered => UiLanguage.Of(offered.Tag)))
        {
            var catalog = new TextCatalog(language);
            foreach (var key in new[] { "diagnostic.odf020", "diagnostic.odf020.one", "diagnostic.odf040", "diagnostic.odf040.one" })
                Assert.Contains("PulseOffice", catalog[key], StringComparison.Ordinal);
        }
    }
}
