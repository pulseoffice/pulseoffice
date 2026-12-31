using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts.Plots;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class CombinationPlotTests
{
    private static readonly Rect Plot = new(0, 0, 300, 200);

    private static ChartFrame Frame(IReadOnlyList<ChartType> types, params double[] values) =>
        new(null!, new ChartDefinition { Id = "c", Type = ChartType.ColumnLine, SourceSheet = "S", SourceRange = "A1:C3", SeriesTypes = types },
            new ChartData(["A"], [.. values.Select((value, index) => new ChartSeries($"S{index}", [value]))]), Plot, Plot);

    private static IChartPlot Resolved(ChartFrame frame) =>
        ((IChartPlot)new CombinationPlot([new BarPlot(), new LinePlot(), new PiePlot(), new RadarPlot(), new FinancialPlot()], new ChartCombination()))
            .For(frame.Definition, frame.Data.Series.Count);

    [Fact]
    public void Stacked_columns_stand_on_each_other_beside_a_line_on_the_same_scale()
    {
        var frame = Frame([ChartType.StackedColumn, ChartType.StackedColumn, ChartType.Line], 4, 6, 3);
        var plot = Resolved(frame);
        var scale = plot.ValueAxis(frame)!;

        var labels = plot.DataLabels(frame).ToDictionary(label => label.Series);

        Assert.Equal(10, scale.Maximum);
        Assert.Equal(scale.Position(10), labels[1].Anchor.Y, 3);
        Assert.Equal(scale.Position(4), labels[1].Base!.Value.Y, 3);
        Assert.Equal(labels[0].Anchor.X, labels[1].Anchor.X, 3);
        Assert.Equal(scale.Position(3), labels[2].Anchor.Y, 3);
    }

    [Fact]
    public void Percent_columns_fill_the_whole_axis()
    {
        var frame = Frame([ChartType.PercentStackedColumn, ChartType.PercentStackedColumn, ChartType.Line], 1, 3, 50);
        var plot = Resolved(frame);

        Assert.Equal(100, plot.ValueAxis(frame)!.Maximum);
        Assert.Equal(Plot.Y, plot.DataLabels(frame).Single(label => label.Series == 1).Anchor.Y, 3);
    }

    [Fact]
    public void Bars_run_across_while_a_line_stays_upright()
    {
        var frame = Frame([ChartType.Bar, ChartType.Line], 10, 5);
        var plot = Resolved(frame);

        var labels = plot.DataLabels(frame).ToDictionary(label => label.Series);

        Assert.True(plot.HorizontalAxis(ChartType.ColumnLine));
        Assert.Equal(Plot.Right, labels[0].Anchor.X, 3);
        Assert.Equal(new Point(150, 100), labels[1].Anchor);
        Assert.True(plot.HorizontalSeries(frame, 0));
        Assert.False(plot.HorizontalSeries(frame, 1));
    }

    [Fact]
    public void Columns_of_two_stackings_share_the_category_side_by_side()
    {
        var frame = Frame([ChartType.Column, ChartType.StackedColumn, ChartType.StackedColumn], 4, 2, 2);

        var labels = Resolved(frame).DataLabels(frame).ToDictionary(label => label.Series);

        Assert.InRange(labels[0].Anchor.X, 0, 150);
        Assert.InRange(labels[1].Anchor.X, 150, 300);
    }

    [Fact]
    public void Round_groups_alone_draw_no_axes()
    {
        var round = Frame([ChartType.Pie, ChartType.Doughnut], 1, 2);
        var mixed = Frame([ChartType.Pie, ChartType.Column], 1, 2);

        Assert.False(Resolved(round).DrawsAxes);
        Assert.True(Resolved(mixed).DrawsAxes);
        Assert.Equal(["A", "S1"], Resolved(mixed).Legend(mixed.Definition, mixed.Data).Select(item => item.Name));
    }

    [Fact]
    public void Prices_with_volume_scale_apart()
    {
        var frame = Frame([ChartType.Column, ChartType.StockHighLowClose, ChartType.StockHighLowClose, ChartType.StockHighLowClose], 5000, 12, 8, 10);
        var definition = frame.Definition;
        for (var series = 1; series < 4; series++) definition = definition.WithSeriesFormat(series, new ChartSeriesFormat { SecondaryAxis = true });
        frame = frame with { Definition = definition };

        var plot = Resolved(frame);

        Assert.True(plot.ValueAxis(frame)!.Maximum >= 5000);
        Assert.InRange(plot.SecondaryValueAxis(frame)!.Maximum, 12, 14);
    }
}
