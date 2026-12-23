using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class Round365PaletteGestureTests
{
    private static CommandDefinition Command(string id, ModuleKind module, string gesture) => new()
    {
        Id = new CommandId(id),
        Module = module,
        DefaultGesture = gesture,
        Execute = (_, _) => Task.CompletedTask,
    };

    [Fact]
    public void The_palette_hint_is_empty_where_a_module_command_shadows_its_shortcut()
    {
        var registry = new CommandRegistry(new FakeTextCatalog());
        registry.Register(Command("shell.view.commandPalette", ModuleKind.Shell, "Ctrl+Shift+P"));
        registry.Register(Command("deck.export.svg", ModuleKind.Presentations, "Ctrl+Shift+P"));
        var palette = new CommandId("shell.view.commandPalette");

        Assert.Null(registry.EffectiveGesture(palette, new CommandContext(ModuleKind.Presentations, SelectionKind.None, DocumentState.None)));
        Assert.Equal("Ctrl+Shift+P", registry.EffectiveGesture(palette, new CommandContext(ModuleKind.Sheets, SelectionKind.None, DocumentState.None)));
    }
}
