using PulseOffice.Charts;
using Xunit;

namespace PulseOffice.Charts.Tests;

public sealed class Round382ChartScaleAndLanesTests
{
    [Fact]
    public void A_fixed_minimum_with_a_major_unit_counts_ticks_from_the_minimum()
    {
        var scale = new ChartAxisScaling().Apply(new PlotScale(0, 40, 0, 100), new ChartAxisScale { Minimum = 5, Maximum = 40.5, MajorUnit = 7.5 });

        Assert.Equal([5d, 12.5, 20, 27.5, 35], scale.Divisions());
    }

    [Fact]
    public void An_automatic_minimum_keeps_round_ticks()
    {
        var scale = new ChartAxisScaling().Apply(new PlotScale(5, 40, 0, 100), new ChartAxisScale { MajorUnit = 7.5 });

        Assert.Equal(7.5, scale.Divisions()[0]);
    }

    [Fact]
    public void Xy_lanes_take_x_from_the_category_values_or_from_the_first_series()
    {
        var lanes = new XyChartLanes();
        var fromCategories = new ChartData(["1", "2"], [new ChartSeries("Y", [3, 4]), new ChartSeries("Size", [5, 6])]) { XValues = [1, 2] };
        var fromSeries = new ChartData(["1", "2"], [new ChartSeries("X", [1, 2]), new ChartSeries("Y", [3, 4]), new ChartSeries("Size", [5, 6])]);

        Assert.Equal(new XyPlotted(0, 1), Assert.Single(lanes.Of(ChartType.Bubble, fromCategories)!.Plotted));
        Assert.Equal(new XyPlotted(1, 2), Assert.Single(lanes.Of(ChartType.Bubble, fromSeries)!.Plotted));
        Assert.Equal([1d, 2], lanes.Of(ChartType.Scatter, fromSeries)!.X);
        Assert.Equal(2, lanes.Of(ChartType.Scatter, fromSeries)!.Plotted.Count);
    }

    [Fact]
    public void Stock_charts_name_the_series_they_need_when_the_data_has_too_few()
    {
        var requirements = new ChartSeriesRequirements();
        var two = new ChartData(["a"], [new ChartSeries("Sales", [1]), new ChartSeries("Costs", [2])]);

        Assert.False(requirements.Met(ChartType.StockHighLowClose, two));
        Assert.Equal("chart.picker.needs.openHighLowClose", requirements.For(ChartType.Candlestick).NoticeKey);
        Assert.True(requirements.Met(ChartType.Column, two));
    }
}
