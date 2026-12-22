using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings.Navigation;
using Xunit;

namespace PulseOffice.Settings.Tests;

public sealed class Round340SettingsPageTitlesTests
{
    private static SettingDefinition Define(string category, ModuleKind module) => new()
    {
        Key = "probe",
        Kind = SettingKind.Boolean,
        DefaultValue = false,
        Category = category,
        Module = module,
    };

    [Theory]
    [InlineData(UiLanguage.English)]
    [InlineData(UiLanguage.Italian)]
    [InlineData(UiLanguage.German)]
    [InlineData(UiLanguage.Spanish)]
    [InlineData(UiLanguage.French)]
    public void Every_settings_page_title_is_resolved_text(UiLanguage language)
    {
        var titles = new SettingsPageTitles(new TextCatalog(language));

        foreach (var module in new[] { ModuleKind.Documents, ModuleKind.Sheets, ModuleKind.Presentations })
            Assert.Equal(ModuleIdentity.For(module).BrandName, titles.Of(Define("view", module)));
        var appearance = titles.Of(Define("appearance", ModuleKind.Shell));
        Assert.DoesNotContain('[', appearance);
        Assert.DoesNotContain('⟦', appearance);
    }
}
