using PulseOffice.Foundation.Languages;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Fonts;
using PulseOffice.UI.Controls.Notifications;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class InterfaceFontFallbacksTests
{
    [Theory]
    [InlineData("ja", HostSystemKind.Windows, "Yu Gothic UI", '語')]
    [InlineData("ko", HostSystemKind.MacOS, "Apple SD Gothic Neo", '한')]
    [InlineData("zh-Hans", HostSystemKind.Linux, "Noto Sans CJK SC", '语')]
    [InlineData("zh-Hant", HostSystemKind.Linux, "Noto Sans CJK TC", '語')]
    [InlineData("ur", HostSystemKind.Linux, "Noto Sans Arabic", 'ہ')]
    [InlineData("hi", HostSystemKind.Windows, "Nirmala UI", 'ह')]
    public void The_interface_language_chooses_the_fonts_of_its_script(string language, HostSystemKind system, string family, char letter)
    {
        var fallbacks = new InterfaceFontFallbacks(LanguageTable.Shared, new FixedHostSystem(system));

        fallbacks.Use(language);

        Assert.Equal(family, fallbacks[0].FontFamily.Name);
        Assert.All(fallbacks, fallback => Assert.True(fallback.UnicodeRange.IsInRange(letter) && !fallback.UnicodeRange.IsInRange('a')));
        fallbacks.Use("it");
        Assert.Empty(fallbacks);
    }

    [Fact]
    public void Every_script_beyond_Latin_Cyrillic_and_Greek_has_fonts_on_the_three_systems()
    {
        foreach (var system in new[] { HostSystemKind.Windows, HostSystemKind.MacOS, HostSystemKind.Linux })
        {
            var fallbacks = new InterfaceFontFallbacks(LanguageTable.Shared, new FixedHostSystem(system));
            foreach (var language in LanguageTable.Shared.All)
            {
                fallbacks.Use(language.Tag);
                Assert.Equal(language.Script is "Latn" or "Cyrl" or "Grek", fallbacks.Count == 0);
            }
        }
    }

    private sealed class Source : ITextCatalogSource
    {
        public IReadOnlyCollection<string> Tags => ["en", "ja", "ru"];

        public IReadOnlyDictionary<string, string> Read(UiLanguage language) => language.Tag switch
        {
            "en" => new Dictionary<string, string> { ["saved"] = "{0} files saved", ["saved.one"] = "One file saved" },
            "ja" => new Dictionary<string, string> { ["saved"] = "{0} saved ja" },
            _ => new Dictionary<string, string> { ["saved"] = "{0} saved ru", ["saved.one"] = "{0} saved one", ["saved.few"] = "{0} saved few", ["saved.many"] = "{0} saved many" },
        };
    }

    [Theory]
    [InlineData("ru", 1, "en", "One file saved")]
    [InlineData("ru", 3, "en", "3 files saved")]
    [InlineData("en", 1, "ja", "1 saved ja")]
    [InlineData("en", 21, "ru", "21 saved one")]
    [InlineData("ja", 5, "ru", "5 saved many")]
    public void An_old_notification_is_translated_with_the_plural_form_of_the_new_language(string from, int count, string to, string expected)
    {
        var texts = new TextCatalog(new Source(), UiLanguage.Of(from));
        var record = new NotificationRecord(new Notification(texts.Format("saved", count), NotificationSeverity.Info), DateTimeOffset.UnixEpoch, Language: texts.Language);

        texts.Use(UiLanguage.Of(to));

        Assert.Equal(expected, new NotificationTranslation(texts).MessageOf(record));
    }
}
