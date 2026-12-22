using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;

namespace PulseOffice.Settings.Navigation;

public interface ISettingsPageTitles
{
    string Of(SettingsPage page);

    string Of(SettingDefinition definition);
}

public sealed class SettingsPageTitles(ITextCatalog texts) : ISettingsPageTitles
{
    public string Of(SettingsPage page)
    {
        ArgumentNullException.ThrowIfNull(page);
        return page.IsModule ? ModuleIdentity.For(page.Module).BrandName : texts[page.TitleKey];
    }

    public string Of(SettingDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Module == ModuleKind.Shell
            ? texts[SettingCategoryPath.TitleKeyOf(SettingCategoryPath.Of(definition).Page)]
            : ModuleIdentity.For(definition.Module).BrandName;
    }
}
