using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class Round415ContextMenuTests
{
    [Fact]
    public void A_command_locked_by_protection_stays_greyed_while_others_disappear()
    {
        var texts = new FakeTextCatalog();
        CommandDefinition Command(string id, bool greyed)
        {
            texts.Add($"command.{id}.title", id);
            return new CommandDefinition
            {
                Id = new CommandId(id), Module = ModuleKind.Shell, MenuPath = "sheet/edit", ContextPaths = ["tab/edit"],
                Surface = CommandSurface.ContextMenu, EnabledWhen = _ => false, GreyedInContextWhen = _ => greyed,
                Execute = (_, _) => Task.CompletedTask,
            };
        }

        var registry = new CommandRegistry(texts);
        registry.RegisterRange([Command("t.locked", true), Command("t.absent", false)]);

        var commands = registry.BuildContextMenu(new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.DocumentOpen), "tab")
            .SelectMany(Leaves).Select(command => command.Id.Value);

        Assert.Equal(["t.locked"], commands);
    }

    private static IEnumerable<CommandDefinition> Leaves(CommandNode node) =>
        node.Command is { } command ? [command] : node.Children.SelectMany(Leaves);
}
