using PulseOffice.Desktop.Composition;
using Xunit;

namespace PulseOffice.Desktop.Tests;

[Collection(HeadlessDesktopCollection.Name)]
public sealed class BatteryU1RibbonPlacementTests
{
    [Fact]
    public void The_conditional_formatting_gallery_opens_as_tiles_from_its_ribbon_drop_down() =>
        Assert.Equal("home/styles/conditional", PulseRibbonLayout.Build().PathFor("ledger.conditional.gallery"));
}
