using System.Globalization;
using PulseOffice.Localization;
using Xunit;

namespace PulseOffice.Localization.Tests;

public sealed class InterfaceLanguageNamesTests
{
    [Fact]
    public void Language_names_follow_the_interface_language_and_not_the_system()
    {
        var system = CultureInfo.CurrentUICulture;
        var texts = new TextCatalog(UiLanguage.German);
        var names = new InterfaceLanguageNames(texts);

        Assert.StartsWith("Italienisch", names.Localized("it-IT"), StringComparison.Ordinal);

        texts.Use(UiLanguage.English);
        Assert.StartsWith("Italian", names.Localized("it-IT"), StringComparison.Ordinal);
        Assert.DoesNotContain("isch", names.Localized("it-IT"), StringComparison.Ordinal);

        texts.Use(UiLanguage.Italian);
        Assert.StartsWith("inglese", names.Localized("en-US"), StringComparison.OrdinalIgnoreCase);
        Assert.Equal(system, CultureInfo.CurrentUICulture);
    }

    [Fact]
    public void An_unknown_tag_has_no_name() =>
        Assert.Null(new InterfaceLanguageNames(new TextCatalog(UiLanguage.English)).Localized("not a tag!"));
}
