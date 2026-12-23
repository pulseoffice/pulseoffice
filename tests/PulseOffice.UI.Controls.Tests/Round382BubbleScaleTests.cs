using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts.Plots;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round382BubbleScaleTests
{
    [Fact]
    public void Bubble_axes_leave_room_for_the_largest_bubble_at_both_ends()
    {
        var data = new ChartData(["1", "2", "3", "4"], [new ChartSeries("Y", [10, 25, 18, 30]), new ChartSeries("Dim", [5, 12, 8, 20])]) { XValues = [1, 2, 3, 4] };
        var plot = new Rect(0, 0, 300, 200);
        var frame = new ChartFrame(null!, new ChartDefinition { Id = "b", Type = ChartType.Bubble, SourceSheet = string.Empty, SourceRange = string.Empty }, data, plot, plot);
        var scatter = new ScatterPlot();

        var vertical = scatter.ValueAxis(frame)!;
        var horizontal = scatter.CategoryValueAxis(frame)!;

        Assert.True(vertical.Position(30) >= plot.Y + 18 && vertical.Position(10) <= plot.Bottom - 18);
        Assert.True(horizontal.Position(1) >= plot.X + 18 && horizontal.Position(4) <= plot.Right - 18);
    }
}
