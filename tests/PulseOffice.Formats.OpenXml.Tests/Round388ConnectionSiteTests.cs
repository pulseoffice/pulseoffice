using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round388ConnectionSiteTests
{
    private static readonly ObjectElement Hexagon = new()
    {
        Id = "h",
        Bounds = new DocumentRect(new Twip(0), new Twip(0), new Twip(2000), new Twip(1000)),
        Content = new ShapeObject { Id = "h", Shape = ShapeKind.Hexagon },
    };

    [Theory]
    [InlineData(ConnectorSite.Right, 0U)]
    [InlineData(ConnectorSite.Left, 3U)]
    [InlineData(ConnectorSite.Automatic, 0U)]
    public void Hexagon_sites_follow_the_preset_connection_list(ConnectorSite site, uint expected)
    {
        Assert.Equal(expected, new OoxmlConnectionSites().Index(Hexagon, site, (2000, 500)));
    }

    [Fact]
    public void Rectangle_keeps_its_four_sites()
    {
        var rectangle = Hexagon with { Content = new ShapeObject { Id = "h", Shape = ShapeKind.Rectangle } };

        Assert.Equal(3U, new OoxmlConnectionSites().Index(rectangle, ConnectorSite.Right, (2000, 500)));
    }
}
