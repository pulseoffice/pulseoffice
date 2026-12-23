using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts.Plots;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round382DataLabelPlacementTests
{
    private readonly ChartLabelLayout _layout = new();

    [Fact]
    public void An_automatic_label_moves_off_a_label_already_placed_on_the_same_spot()
    {
        var label = new ChartDataLabel(new Point(100, 100), 10);
        var size = new Size(30, 12);
        var first = _layout.Place(label, size, DataLabelPlacement.Automatic, [], [], [], new Rect(0, 0, 400, 300));
        var second = _layout.Place(label, size, DataLabelPlacement.Automatic, [new Rect(first, size)], [], [], new Rect(0, 0, 400, 300));

        Assert.False(new Rect(first, size).Intersects(new Rect(second, size)));
    }

    [Fact]
    public void A_label_stays_inside_the_content_area_below_the_title()
    {
        var label = new ChartDataLabel(new Point(100, 30), 12);
        var origin = _layout.Place(label, new Size(30, 12), DataLabelPlacement.Above, [], [], [], new Rect(10, 34, 300, 200));

        Assert.True(origin.Y >= 34);
    }
}
