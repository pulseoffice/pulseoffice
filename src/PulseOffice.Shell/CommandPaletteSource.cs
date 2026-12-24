using PulseOffice.Localization;
using PulseOffice.UI.Commands;

namespace PulseOffice.Shell;

public interface ICommandPaletteSource
{
    IReadOnlyList<CommandPaletteSection> Sections(string query, CommandContext context);

    void Chosen(CommandDefinition command);
}

public sealed class CommandPaletteSource(
    CommandRegistry registry, IRecentCommands recent, ITextCatalog texts, ISettingsPaletteEntries? settings = null, IDocumentPaletteEntries? documentEntries = null) : ICommandPaletteSource
{
    private const int ResultLimit = 50;

    public IReadOnlyList<CommandPaletteSection> Sections(string query, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        if (!string.IsNullOrWhiteSpace(query)) return Found(query, context);

        var applicable = registry.Applicable(context, CommandSurface.Palette).ToList();
        var available = new Dictionary<string, CommandDefinition>(StringComparer.Ordinal);
        foreach (var command in applicable) available.TryAdd(command.Id.Value, command);

        var recentItems = recent.Items
            .Select(id => available.GetValueOrDefault(id.Value))
            .OfType<CommandDefinition>()
            .Select(command => registry.Present(command, context))
            .ToList();

        var sections = new List<CommandPaletteSection>();
        if (recentItems.Count > 0) sections.Add(new CommandPaletteSection(texts["palette.recent"], recentItems));

        var shown = recentItems.Select(item => item.Command.Id.Value).ToHashSet(StringComparer.Ordinal);

        sections.AddRange(applicable
            .Where(command => !shown.Contains(command.Id.Value))
            .GroupBy(command => registry.CategoryKeyOf(command) ?? string.Empty)
            .OrderBy(group => group.Key.Length == 0 ? int.MaxValue : registry.MenuRootRank(group.Key))
            .ThenBy(group => group.Key, StringComparer.Ordinal)
            .Select(group => new CommandPaletteSection(
                group.Key.Length == 0 ? texts["palette.other"] : texts[$"menu.{group.Key}"],
                [.. group.Select(command => registry.Present(command, context)).OrderBy(item => item.Title, StringComparer.CurrentCultureIgnoreCase)])));

        return sections;
    }

    private IReadOnlyList<CommandPaletteSection> Found(string query, CommandContext context)
    {
        var sections = new List<CommandPaletteSection>();
        var matches = registry.Search(query, context).Take(ResultLimit).ToList();
        var found = (settings?.Matching(query) ?? []).OrderByDescending(entry => registry.Relevance(entry, query)).ToList();
        var commands = new CommandPaletteSection(null, [.. matches.Select(command => registry.Present(command, context))]);
        var settingEntries = new CommandPaletteSection(texts["palette.settings"], [.. found.Select(entry => registry.Present(entry, context))]);
        var macros = documentEntries?.Matching(query, context) ?? [];
        var settingsFirst = found.Count > 0 && registry.Relevance(found[0], query) > Best(matches, query);
        foreach (var section in settingsFirst ? new[] { settingEntries, commands } : [commands, settingEntries])
            if (section.Items.Count > 0) sections.Add(section);
        if (macros.Count > 0) sections.Insert(0, new CommandPaletteSection(texts["palette.macros"], [.. macros.Select(entry => registry.Present(entry, context))]));
        return sections.Count > 0 ? sections : [new CommandPaletteSection(null, [])];
    }

    private int Best(IReadOnlyList<CommandDefinition> commands, string query) =>
        commands.Count == 0 ? 0 : commands.Max(command => registry.Relevance(command, query));

    public void Chosen(CommandDefinition command)
    {
        ArgumentNullException.ThrowIfNull(command);
        recent.Remember(command.Id);
    }
}
