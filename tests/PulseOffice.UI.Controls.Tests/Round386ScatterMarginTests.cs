using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts.Plots;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round386ScatterMarginTests
{
    [Theory]
    [InlineData(ChartType.Scatter)]
    [InlineData(ChartType.ScatterWithLines)]
    public void Scatter_axes_leave_room_for_the_markers_at_the_data_extremes(ChartType type)
    {
        var data = new ChartData(["1", "2", "3", "4"], [new ChartSeries("Y", [10, 30, 20, 40])]) { XValues = [1, 2, 3, 4] };
        var plot = new Rect(0, 0, 300, 200);
        var frame = new ChartFrame(null!, new ChartDefinition { Id = "s", Type = type, SourceSheet = string.Empty, SourceRange = string.Empty }, data, plot, plot);
        var scatter = new ScatterPlot();

        var vertical = scatter.ValueAxis(frame)!;
        var horizontal = scatter.CategoryValueAxis(frame)!;

        Assert.True(vertical.Position(40) >= plot.Y + 4);
        Assert.True(horizontal.Position(1) >= plot.X + 4 && horizontal.Position(4) <= plot.Right - 4);
    }
}
