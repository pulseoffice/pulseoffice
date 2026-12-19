using Avalonia;
using Avalonia.Media;
using PulseOffice.Charts;

namespace PulseOffice.UI.Controls.Charts.Plots;

public sealed class NetworkPlot(IChartFields fields) : ChartPlotBase
{
    public NetworkPlot() : this(new ChartFields()) { }

    public override bool Handles(ChartType type) => type is ChartType.Network;

    public override bool DrawsAxes => false;

    public override IReadOnlyList<ChartLegendItem> Legend(ChartDefinition definition, ChartData data) => [];

    public override void Draw(ChartFrame frame)
    {
        var graph = fields.Network(frame.Data);
        if (graph.Nodes.Count == 0) return;
        var centre = frame.Plot.Center;
        var radius = Math.Min(frame.Plot.Width, frame.Plot.Height) / 2 * 0.75;
        var places = Enumerable.Range(0, graph.Nodes.Count)
            .Select(index => graph.Nodes.Count == 1 ? centre : Polar(centre, radius, -Math.PI / 2 + 2 * Math.PI * index / graph.Nodes.Count))
            .ToArray();
        var heaviest = graph.Edges.Select(edge => edge.Weight).DefaultIfEmpty(1).Max();
        var degree = new double[graph.Nodes.Count];
        foreach (var edge in graph.Edges)
        {
            degree[edge.From] += edge.Weight;
            degree[edge.To] += edge.Weight;
            var pen = new Pen(Brush(frame.Data, edge.From, 0.55), 1 + 4 * edge.Weight / heaviest);
            frame.Context.DrawLine(pen, places[edge.From], places[edge.To]);
        }
        var busiest = degree.DefaultIfEmpty(1).Max();
        for (var node = 0; node < graph.Nodes.Count; node++)
        {
            var size = 5 + 7 * (busiest > 0 ? degree[node] / busiest : 0);
            frame.Context.DrawEllipse(Brush(frame.Data, node), new Pen(frame.Marks.Separator, 1), places[node], size, size);
            var outward = places[node] - centre;
            var length = Math.Max(1, Math.Sqrt(outward.X * outward.X + outward.Y * outward.Y));
            var anchor = places[node] + outward / length * (size + 4);
            WrappedLabel(frame, graph.Nodes[node], new Rect(anchor.X - (outward.X < 0 ? 80 : 0), anchor.Y - 6, 80, 14), 9);
        }
    }
}
