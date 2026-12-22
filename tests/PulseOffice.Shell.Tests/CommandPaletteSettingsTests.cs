using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class CommandPaletteSettingsTests
{
    private sealed class NoRecent : IRecentCommands
    {
        public IReadOnlyList<CommandId> Items => [];

        public void Remember(CommandId id)
        {
        }
    }

    private sealed class DensityEntry : ISettingsPaletteEntries
    {
        public IReadOnlyList<CommandDefinition> Matching(string query) =>
            query.StartsWith("dens", StringComparison.OrdinalIgnoreCase)
                ? [new CommandDefinition { Id = new CommandId("shell.settings.open.appearance.density"), TitleOverride = "Appearance › Density", Execute = (_, _) => Task.CompletedTask }]
                : [];
    }

    [Fact]
    public void A_query_that_names_a_setting_lists_it_in_a_settings_section()
    {
        var texts = new TextCatalog(UiLanguage.English);
        var source = new CommandPaletteSource(new CommandRegistry(texts), new NoRecent(), texts, new DensityEntry());

        var sections = source.Sections("densita", new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.None));

        var settings = Assert.Single(sections, section => section.Title == texts["palette.settings"]);
        Assert.Equal("Appearance › Density", Assert.Single(settings.Items).Title);
    }

    private sealed class AccentedDensityEntry : ISettingsPaletteEntries
    {
        public IReadOnlyList<CommandDefinition> Matching(string query) =>
            [new CommandDefinition { Id = new CommandId("shell.settings.open.appearance.density"), TitleOverride = "Aspetto › Densità", Execute = (_, _) => Task.CompletedTask }];
    }

    [Fact]
    public void A_setting_that_matches_better_than_any_command_comes_first()
    {
        var texts = new TextCatalog(UiLanguage.English);
        var registry = new CommandRegistry(texts);
        registry.Register(new CommandDefinition
        {
            Id = new CommandId("shell.test.settings"), Module = ModuleKind.Shell, TitleOverride = "Impostazioni",
            Keywords = ["densita aspetto"], Surface = CommandSurface.Palette, Execute = (_, _) => Task.CompletedTask,
        });
        var source = new CommandPaletteSource(registry, new NoRecent(), texts, new AccentedDensityEntry());

        var sections = source.Sections("densita", new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.None));

        Assert.Equal(texts["palette.settings"], sections[0].Title);
        Assert.Equal("Impostazioni", sections[1].Items[0].Title);
    }
}
