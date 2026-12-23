using Avalonia;
using PulseOffice.Charts;
using PulseOffice.UI.Controls.Charts.Plots;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class Round370ChartAndTemplateTests
{
    private static readonly Rect Plot = new(0, 0, 300, 200);

    [Fact]
    public void Clustered_columns_on_two_axes_overlap_as_each_axis_group_is_clustered_on_its_own()
    {
        var data = new ChartData(["A", "B"], [new ChartSeries("Sales", [100, 150]), new ChartSeries("Margin", [0.1, 0.15]), new ChartSeries("Cost", [50, 60])]);
        var definition = new ChartDefinition { Id = "c", Type = ChartType.Column, SourceSheet = "S", SourceRange = "A1:D3" }
            .WithSeriesFormat(1, new ChartSeriesFormat { SecondaryAxis = true });
        var labels = new BarPlot().DataLabels(new ChartFrame(null!, definition, data, Plot, Plot)).Where(label => label.Index == 0).ToList();

        var sales = labels.Single(label => label.Series == 0).Anchor.X;
        var margin = labels.Single(label => label.Series == 1).Anchor.X;
        var cost = labels.Single(label => label.Series == 2).Anchor.X;

        Assert.True(cost > sales);
        Assert.Equal((sales + cost) / 2, margin, 3);
    }
}
