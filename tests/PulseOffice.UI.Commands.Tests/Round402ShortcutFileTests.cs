using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands.Shortcuts;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class Round402ShortcutFileTests
{
    private static CommandDefinition Command(string id, string? gesture) => new()
    {
        Id = new CommandId(id),
        MenuPath = "file",
        Module = ModuleKind.Shell,
        DefaultGesture = gesture,
        Surface = CommandSurface.Advanced,
        Execute = (_, _) => Task.CompletedTask,
    };

    private static ShortcutDraft Draft(params CommandDefinition[] commands)
    {
        var registry = new CommandRegistry(new FakeTextCatalog());
        registry.RegisterRange(commands);
        return new ShortcutDraftFactory(ReservedShortcutTable.ForSystem(false)).Create(new ShortcutCatalog(registry).Entries());
    }

    [Fact]
    public void A_file_naming_a_command_twice_is_not_a_shortcut_file()
    {
        Assert.Null(new ShortcutFile().Read("{\"format\":\"pulseoffice-shortcuts\",\"bindings\":{\"a\":\"Ctrl+K\",\"a\":\"Ctrl+J\"}}"));
    }

    [Fact]
    public void Imported_bindings_that_swap_keys_load_as_a_whole_set_in_any_order()
    {
        var draft = Draft(Command("open", "Ctrl+O"), Command("save", "Ctrl+S"));
        var read = new ShortcutFile().Read("{\"format\":\"pulseoffice-shortcuts\",\"bindings\":{\"open\":\"Ctrl+S\",\"save\":\"Ctrl+Alt+S\"}}")!;

        Assert.Equal(2, draft.Load(read));
        Assert.Equal("Ctrl+S", draft.GestureOf("open"));
        Assert.Equal("Ctrl+Alt+S", draft.GestureOf("save"));
        Assert.Empty(draft.ConflictsOf("open"));
    }
}
