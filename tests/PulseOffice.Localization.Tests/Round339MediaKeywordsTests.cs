using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class Round339MediaKeywordsTests
{
    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void Inserting_media_is_found_by_audio_and_video(UiLanguage language)
    {
        var keywords = new TextCatalog(language)["command.deck.insert.media.keywords"];

        Assert.Contains("audio", keywords, StringComparison.OrdinalIgnoreCase);
        Assert.True(System.Globalization.CultureInfo.InvariantCulture.CompareInfo.IndexOf(keywords, "vid",
            System.Globalization.CompareOptions.IgnoreCase | System.Globalization.CompareOptions.IgnoreNonSpace) >= 0, keywords);
    }
}
