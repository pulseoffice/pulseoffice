using PulseOffice.Desktop.Composition;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class Round399MenuOutlineTests
{
    [Theory]
    [InlineData("ledger.outline.groupRows", "data/outline/group")]
    [InlineData("ledger.outline.ungroup", "data/outline/group")]
    [InlineData("ledger.outline.auto", "data/outline/outline")]
    [InlineData("ledger.pivot.group", "data/pivot")]
    public void Sheet_outline_commands_have_their_own_data_submenu(string command, string path) =>
        Assert.Equal(path, PulseMenuLayout.Build().PathFor(command));
}
