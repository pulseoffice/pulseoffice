using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Ribbon;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class RibbonNumberBoxTests
{
    [Fact]
    public Task A_size_typed_in_the_box_and_confirmed_with_Enter_runs_the_command_with_that_number() => MacroEventsViewTests.Session.Dispatch(() =>
    {
        var spec = new NumberBoxSpec(() => 12, [8, 12, 24], 2, 999);
        var command = new CommandDefinition { Id = new CommandId("test.size"), RibbonControl = spec, Execute = (_, _) => Task.CompletedTask };
        var item = new RibbonItem(command, true, "Size", null);
        var services = new RibbonServices(
            new IconCatalog(), new TextCatalog(UiLanguage.English), null, new RibbonStripLayout(), new RibbonReductionPlanner(),
            new RibbonSlotCatalog([new NumberBoxSlotFactory()]));
        var invocations = new List<RibbonInvocation>();
        var slot = new NumberBoxSlot(item, RibbonForm.Full, new RibbonBuildContext(services, DesignTokens.For(InterfaceDensity.Compact), invocations.Add));
        var box = Avalonia.LogicalTree.LogicalExtensions.GetLogicalDescendants(slot).OfType<TextBox>().Single();

        box.Text = "28";
        box.RaiseEvent(new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = Key.Enter });

        var invocation = Assert.Single(invocations);
        Assert.Equal(("test.size", (object?)28d), (invocation.CommandId, invocation.Argument));
        return Task.CompletedTask;
    }, CancellationToken.None);
}
