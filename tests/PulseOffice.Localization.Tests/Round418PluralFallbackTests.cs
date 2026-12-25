using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round418PluralFallbackTests
{
    private sealed class Source : ITextCatalogSource
    {
        public IReadOnlyCollection<string> Tags => ["en", "de"];

        public IReadOnlyDictionary<string, string> Read(UiLanguage language) => language == UiLanguage.English
            ? new Dictionary<string, string> { ["files"] = "{0} files", ["files.one"] = "{0} file", ["only"] = "{0} items", ["only.one"] = "{0} item" }
            : new Dictionary<string, string> { ["files"] = "{0} Dateien" };
    }

    [Fact]
    public void A_language_without_a_singular_form_keeps_its_own_text_for_one()
    {
        var texts = new TextCatalog(new Source(), UiLanguage.German);

        Assert.Equal("1 Dateien", texts.Format("files", 1));
        Assert.Equal("1 item", texts.Format("only", 1));
        texts.Use(UiLanguage.English);
        Assert.Equal("1 file", texts.Format("files", 1));
    }
}
