using PulseOffice.Document.Forms;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class FormFocusOrderTests
{
    private readonly FormFocusOrder _order = new(new FormControlCatalog());

    private static FormControlObject Control(string id, FormControlKind kind, FormControlProperties properties) => new() { Id = id, ControlKind = kind, Properties = properties };

    [Fact]
    public void The_first_control_is_the_lowest_in_tab_order_that_can_take_the_keyboard()
    {
        var first = _order.First(
        [
            Control("late", FormControlKind.TextBox, new() { TabIndex = 3 }),
            Control("label", FormControlKind.Label, new() { TabIndex = 0 }),
            Control("disabled", FormControlKind.TextBox, new() { TabIndex = 0, Enabled = false }),
            Control("skipped", FormControlKind.TextBox, new() { TabIndex = 0, TabStop = false }),
            Control("combo", FormControlKind.ComboBox, new() { TabIndex = 1 }),
        ]);

        Assert.Equal("combo", first?.Id);
        Assert.Null(_order.First([]));
    }
}
