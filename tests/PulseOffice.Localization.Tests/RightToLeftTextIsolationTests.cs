using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class RightToLeftTextIsolationTests
{
    private sealed class Source : ITextCatalogSource
    {
        public IReadOnlyCollection<string> Tags => ["en", "he"];

        public IReadOnlyDictionary<string, string> Read(UiLanguage language) => new Dictionary<string, string> { ["saved"] = "{0}: {1}" };
    }

    [Fact]
    public void Texts_put_into_a_right_to_left_sentence_are_isolated_and_numbers_are_not()
    {
        var texts = new TextCatalog(new Source(), UiLanguage.Of("he"));

        Assert.True(texts.IsRightToLeft);
        Assert.Equal("\u2068\u200E/home/a.odt\u200E\u2069: 3", texts.Format("saved", "/home/a.odt", 3));
        Assert.Equal("/home/a.odt: 3", texts.FormatPlain("saved", "/home/a.odt", 3));
        Assert.Equal("\u2068\u200Ea.odt\u200E\u2069", texts.Isolated("a.odt"));
        Assert.Equal(string.Empty, texts.Isolated(string.Empty));

        texts.Use(UiLanguage.English);
        Assert.False(texts.IsRightToLeft);
        Assert.Equal("/home/a.odt: 3", texts.Format("saved", "/home/a.odt", 3));
        Assert.Equal("a.odt", texts.Isolated("a.odt"));
    }
}
