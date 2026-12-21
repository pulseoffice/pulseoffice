using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Commands.Shortcuts;
using Xunit;

namespace PulseOffice.UI.Commands.Tests;

public sealed class DefaultGestureChoiceTests
{
    private static readonly CommandDefinition Replace = new()
    {
        Id = new CommandId("test.replace"),
        Surface = CommandSurface.Common,
        Module = ModuleKind.Shell,
        DefaultGesture = "Ctrl+H",
        MacGesture = "Ctrl+Alt+F",
        Execute = (_, _) => Task.CompletedTask,
    };

    [Theory]
    [InlineData(false, "Ctrl+H")]
    [InlineData(true, "Ctrl+Alt+F")]
    public void The_registry_binds_the_gesture_of_the_running_system(bool macOS, string expected)
    {
        var registry = new CommandRegistry(new FakeTextCatalog(), macOS ? new MacDefaultGestureChoice() : new PcDefaultGestureChoice());
        registry.Register(Replace);

        Assert.Equal(expected, registry.Find(Replace.Id)!.DefaultGesture);
        Assert.Equal(expected, registry.FactoryGestureOf(Replace.Id));
    }

    [Fact]
    public void A_command_without_a_mac_gesture_keeps_its_default_on_macOS() =>
        Assert.Equal("Ctrl+H", new MacDefaultGestureChoice().Choose(Replace with { MacGesture = null }));

    [Fact]
    public void A_command_whose_mac_gesture_is_empty_has_none_on_macOS() =>
        Assert.Null(new MacDefaultGestureChoice().Choose(Replace with { MacGesture = string.Empty }));
}
