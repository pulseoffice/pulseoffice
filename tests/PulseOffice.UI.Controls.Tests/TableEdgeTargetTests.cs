using PulseOffice.UI.Controls.Tables;
using PulseOffice.UI.Theming;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class TableEdgeTargetTests
{
    [Fact]
    public void Table_edge_buttons_are_touch_targets_in_touch_and_unchanged_in_compact()
    {
        Assert.Equal<(double, double)>((TableEdgeChrome.ButtonSize, 32),
            (TableEdgeChrome.Extent(DesignTokens.For(InterfaceDensity.Compact)), TableEdgeChrome.Extent(DesignTokens.For(InterfaceDensity.Touch))));
    }

    [Theory]
    [InlineData("shell.file.templates.documents")]
    [InlineData("shell.file.templates.sheets")]
    [InlineData("shell.file.templates.presentations")]
    public void Every_module_template_command_has_an_icon(string command) =>
        Assert.True(new PulseOffice.UI.Icons.IconCatalog().Contains(command));
}
