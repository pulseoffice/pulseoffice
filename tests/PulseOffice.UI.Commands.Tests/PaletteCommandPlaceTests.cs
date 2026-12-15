using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class PaletteCommandPlaceTests
{
    [Fact]
    public void Two_commands_with_one_title_are_told_apart_by_their_menu_or_ribbon_place()
    {
        var texts = new FakeTextCatalog();
        texts.Add("command.a.zoomDialog.title", "Zoom…");
        texts.Add("command.a.zoomTransition.title", "Zoom");
        texts.Add("menu.view", "View");
        texts.Add("ribbon.transitions", "Transitions");
        texts.Add("ribbon.transitions.kinds", "Transition");
        var registry = new CommandRegistry(texts);
        CommandDefinition Command(string id) => new() { Id = new CommandId(id), Surface = CommandSurface.Common, Module = ModuleKind.Presentations, Execute = (_, _) => Task.CompletedTask };

        var dialog = registry.Present(Command("a.zoomDialog") with { MenuPath = "view" });
        var transition = registry.Present(Command("a.zoomTransition") with { RibbonPath = "transitions/kinds" });

        Assert.Equal("View", dialog.Path);
        Assert.Equal("Transitions › Transition", transition.Path);
    }
}
