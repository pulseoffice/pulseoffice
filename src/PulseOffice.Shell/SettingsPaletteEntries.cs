using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Settings;
using PulseOffice.Settings.Navigation;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Settings;

namespace PulseOffice.Shell;

public interface ISettingsPaletteEntries
{
    IReadOnlyList<CommandDefinition> Matching(string query);
}

public sealed class NoSettingsPaletteEntries : ISettingsPaletteEntries
{
    public IReadOnlyList<CommandDefinition> Matching(string query) => [];
}

public sealed class SettingsPaletteEntries(ISettingsService settings, ISettingsDialog dialog, ITextCatalog texts) : ISettingsPaletteEntries
{
    private const int Limit = 8;

    public IReadOnlyList<CommandDefinition> Matching(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        return [.. settings.Search(query).Take(Limit).Select(Entry)];
    }

    private CommandDefinition Entry(SettingDefinition definition)
    {
        var page = SettingCategoryPath.Of(definition).Page;
        return new CommandDefinition
        {
            Id = new CommandId($"shell.settings.open.{definition.Key}"),
            Module = ModuleKind.Shell,
            IconKey = "shell.tools.options",
            TitleOverride = $"{texts[SettingCategoryPath.TitleKeyOf(page)]} › {texts[definition.TitleKey]}",
            Surface = CommandSurface.Palette,
            Execute = (_, ct) => dialog.ShowSettingAsync(definition.Key, ct),
        };
    }
}
