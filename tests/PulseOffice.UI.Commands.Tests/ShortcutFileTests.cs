using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands.Shortcuts;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class ShortcutFileTests
{
    private readonly GestureChordParser _parser = new();

    private static CommandDefinition Command(string id, string? gesture) => new()
    {
        Id = new CommandId(id),
        MenuPath = "file",
        Module = ModuleKind.Sheets,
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
    public void Customizations_written_to_a_file_load_into_a_fresh_draft()
    {
        var source = Draft(Command("a", "Ctrl+K"), Command("b", "Ctrl+J"), Command("c", "Ctrl+L"));
        source.Assign("a", _parser.Parse("Ctrl+Shift+K")!, reassign: false);
        source.Remove("b");
        var file = new ShortcutFile();

        var read = file.Read(file.Write(source.Customizations()))!;
        var target = Draft(Command("a", "Ctrl+K"), Command("b", "Ctrl+J"), Command("c", "Ctrl+L"));

        Assert.Equal(2, target.Load(read));
        Assert.Equal("Ctrl+Shift+K", target.GestureOf("a"));
        Assert.Null(target.GestureOf("b"));
        Assert.Equal("Ctrl+L", target.GestureOf("c"));
    }

    [Fact]
    public void Foreign_or_broken_files_are_refused_and_unknown_commands_skipped()
    {
        var file = new ShortcutFile();
        Assert.Null(file.Read("{"));
        Assert.Null(file.Read("{\"format\":\"other\",\"bindings\":{}}"));

        var read = file.Read("{\"format\":\"pulseoffice-shortcuts\",\"bindings\":{\"missing\":\"Ctrl+K\",\"a\":\"Ctrl+Q\"}}")!;
        Assert.Equal(1, Draft(Command("a", "Ctrl+K")).Load(read));
    }

    [Fact]
    public void A_command_with_a_plain_factory_key_accepts_a_plain_key_by_capture()
    {
        var draft = Draft(Command("nudge", "Left"), Command("other", "Ctrl+K"));
        draft.Remove("nudge");

        Assert.True(draft.Assign("nudge", _parser.Parse("Left")!, reassign: false));
        Assert.Equal(ChordProblem.NeedsModifier, draft.Check("other", _parser.Parse("Left")!).Problem);
    }
}
