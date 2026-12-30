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

public sealed class SettingsPaletteEntries(ISettingsService settings, ISettingsDialog dialog, ITextCatalog texts, ISettingsPageTitles titles) : ISettingsPaletteEntries
{
    private const int Limit = 8;

    private readonly PulseOffice.Foundation.Text.ListText _lists = new();

    public IReadOnlyList<CommandDefinition> Matching(string query)
    {
        if (string.IsNullOrWhiteSpace(query)) return [];
        return [.. settings.Search(query).Take(Limit).Select(Entry)];
    }

    private CommandDefinition Entry(SettingDefinition definition)
    {
        return new CommandDefinition
        {
            Id = new CommandId($"shell.settings.open.{definition.Key}"),
            Module = ModuleKind.Shell,
            IconKey = "shell.tools.options",
            TitleOverride = $"{titles.Of(definition)} › {texts[definition.TitleKey]}",
            Keywords = [.. Keywords(definition)],
            Surface = CommandSurface.Palette,
            Execute = (_, ct) => dialog.ShowSettingAsync(definition.Key, ct),
        };
    }

    private IEnumerable<string> Keywords(SettingDefinition definition)
    {
        yield return definition.Key;
        if (texts.Contains(definition.DescriptionKey)) yield return texts[definition.DescriptionKey];
        foreach (var keyword in definition.Keywords) yield return keyword;
        if (texts.Contains(definition.KeywordsKey))
            foreach (var keyword in _lists.ByCommas(texts[definition.KeywordsKey]))
                yield return keyword;
    }
}
