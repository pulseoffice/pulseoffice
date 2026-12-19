using PulseOffice.Charts;
using Xunit;

namespace PulseOffice.Charts.Tests;

public class ChartFieldsTests
{
    private readonly ChartFields _fields = new();

    [Fact]
    public void An_isoline_crosses_each_cell_where_the_level_lies_between_corners()
    {
        IReadOnlyList<IReadOnlyList<double>> grid = [[0, 10], [0, 10]];

        var segment = Assert.Single(_fields.Isolines(grid, 5));

        Assert.Equal((0.5, 0.5), (segment.X1, segment.X2));
        Assert.Empty(_fields.Isolines(grid, 20));
        Assert.Equal([2.5, 5, 7.5], _fields.Levels(0, 10, 3));
    }

    [Fact]
    public void Stem_and_leaf_splits_tens_and_units_and_fills_empty_stems()
    {
        var display = _fields.StemAndLeaf([12, 15, 31, 11]);

        Assert.Equal(1, display.LeafUnit);
        Assert.Equal([1L, 2, 3], display.Rows.Select(row => row.Stem));
        Assert.Equal([1, 2, 5], display.Rows[0].Leaves);
        Assert.Empty(display.Rows[1].Leaves);
    }

    [Fact]
    public void A_network_joins_series_names_to_categories()
    {
        var data = new ChartData(["B", "C"], [new ChartSeries("A", [2, 0]), new ChartSeries("B", [0, 3])]);

        var graph = _fields.Network(data);

        Assert.Equal(["B", "C", "A"], graph.Nodes);
        Assert.Equal([new NetworkEdge(2, 0, 2), new NetworkEdge(0, 1, 3)], graph.Edges);
    }
}
