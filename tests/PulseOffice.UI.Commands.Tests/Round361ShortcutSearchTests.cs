using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands.Shortcuts;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class Round361ShortcutSearchTests
{
    private readonly ShortcutSearch _search = new(GestureNotation.ForSystem(macOS: false));

    private static ShortcutEntry Entry(string gesture) =>
        new("shell.x", ModuleKind.Sheets, "Voce", "Strumenti", "tools", [], gesture, gesture);

    [Fact]
    public void A_typed_chord_does_not_match_a_longer_key_name()
    {
        Assert.True(_search.Matches(Entry("Ctrl+C"), "Ctrl+C", "Ctrl+C"));
        Assert.False(_search.Matches(Entry("Ctrl+Comma"), "Ctrl+Comma", "Ctrl+C"));
        Assert.True(_search.Matches(Entry("Ctrl+Shift+P"), "Ctrl+Shift+P", "Ctrl+Sh"));
    }
}

public sealed class Round361ShortcutScopeTests
{
    private static ShortcutEntry Entry(string id, ModuleKind module, string gesture) =>
        new(id, module, id, null, "tools", [], gesture, gesture);

    [Fact]
    public void A_module_command_taking_a_general_key_shadows_it_only_in_its_module()
    {
        var draft = new ShortcutDraftFactory(ReservedShortcutTable.ForSystem(false)).Create(
        [
            Entry("shell.view.commandPalette", ModuleKind.Shell, "Ctrl+Shift+P"),
            Entry("ledger.clipboard.pasteLink", ModuleKind.Sheets, "Ctrl+Alt+V"),
        ]);
        var chord = new GestureChordParser().Parse("Ctrl+Shift+P")!;

        var check = draft.Check("ledger.clipboard.pasteLink", chord);
        Assert.Empty(check.Conflicts);
        Assert.Equal("shell.view.commandPalette", Assert.Single(check.Shadowed).Id);

        Assert.True(draft.Assign("ledger.clipboard.pasteLink", chord, reassign: false));
        Assert.Equal("Ctrl+Shift+P", draft.GestureOf("shell.view.commandPalette"));
        Assert.Empty(draft.ConflictsOf("shell.view.commandPalette"));
    }
}
