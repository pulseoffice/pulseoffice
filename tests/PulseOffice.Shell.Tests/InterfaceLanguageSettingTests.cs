using PulseOffice.Foundation.Languages;
using PulseOffice.Localization;
using PulseOffice.Localization.Languages;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class InterfaceLanguageSettingTests
{
    private sealed class Catalogs(IReadOnlyCollection<string> tags) : ITextCatalogSource
    {
        public IReadOnlyCollection<string> Tags => tags;

        public IReadOnlyDictionary<string, string> Read(UiLanguage language) => new Dictionary<string, string>();
    }

    private static readonly InterfaceLanguages All = new(LanguageTable.Shared, new Catalogs([.. LanguageTable.Shared.All.Select(language => language.Tag)]));

    [Fact]
    public void The_language_setting_offers_the_system_and_every_language_with_a_catalog_by_its_own_name()
    {
        var setting = new ShellSettings(All).GetSettings().Single(definition => definition.Key == ShellSettingKeys.Language);

        Assert.Equal("system", setting.Choices[0].Value);
        Assert.Equal(LanguageTable.Shared.All.Count + 1, setting.Choices.Count);
        Assert.Contains(setting.Choices, choice => choice is { Value: "ja", Title: "日本語" });
        Assert.True(setting.IsValid("it"));
        Assert.True(setting.IsValid("zh-Hant"));
        Assert.False(setting.IsValid("tlh"));
    }

    [Theory]
    [InlineData("jap", "日本語")]
    [InlineData("giapp", "日本語")]
    [InlineData("espanol", "Español")]
    [InlineData("pt-BR", "Português (Brasil)")]
    [InlineData("ελλ", "Ελληνικά")]
    public void The_language_search_reads_native_English_and_interface_names(string query, string expected)
    {
        var filter = new InterfaceLanguageFilter(All.Offered, new InterfaceLanguageNames(new TextCatalog(UiLanguage.Italian)));
        var choices = All.Offered.Select(language => language.NativeName).ToList();

        Assert.Equal(expected, filter.Filter(choices, query)[0]);
        Assert.Equal(choices, filter.Filter(choices, " "));
        Assert.Empty(filter.Filter(choices, "xyzzy"));
    }
}
