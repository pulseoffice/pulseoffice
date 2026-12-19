namespace PulseOffice.Charts;

public readonly record struct FieldSegment(double X1, double Y1, double X2, double Y2);

public readonly record struct StemRow(long Stem, bool Negative, IReadOnlyList<int> Leaves);

public sealed record StemAndLeafDisplay(double LeafUnit, IReadOnlyList<StemRow> Rows);

public readonly record struct NetworkEdge(int From, int To, double Weight);

public sealed record NetworkGraph(IReadOnlyList<string> Nodes, IReadOnlyList<NetworkEdge> Edges);

public interface IChartFields
{
    IReadOnlyList<double> Levels(double minimum, double maximum, int count);

    IReadOnlyList<FieldSegment> Isolines(IReadOnlyList<IReadOnlyList<double>> grid, double level);

    StemAndLeafDisplay StemAndLeaf(IReadOnlyList<double> values);

    NetworkGraph Network(ChartData data);
}

public sealed class ChartFields : IChartFields
{
    public IReadOnlyList<double> Levels(double minimum, double maximum, int count)
    {
        if (count <= 0 || !double.IsFinite(minimum) || !double.IsFinite(maximum) || maximum <= minimum) return [];
        var step = (maximum - minimum) / (count + 1);
        return [.. Enumerable.Range(1, count).Select(index => minimum + step * index)];
    }

    public IReadOnlyList<FieldSegment> Isolines(IReadOnlyList<IReadOnlyList<double>> grid, double level)
    {
        ArgumentNullException.ThrowIfNull(grid);
        var segments = new List<FieldSegment>();
        for (var row = 0; row + 1 < grid.Count; row++)
        {
            var columns = Math.Min(grid[row].Count, grid[row + 1].Count);
            for (var column = 0; column + 1 < columns; column++)
            {
                var corners = new[]
                {
                    (X: (double)column, Y: (double)row, V: grid[row][column]),
                    (X: column + 1.0, Y: (double)row, V: grid[row][column + 1]),
                    (X: column + 1.0, Y: row + 1.0, V: grid[row + 1][column + 1]),
                    (X: (double)column, Y: row + 1.0, V: grid[row + 1][column]),
                };
                if (corners.Any(corner => !double.IsFinite(corner.V))) continue;
                var crossings = new List<(double X, double Y)>();
                for (var edge = 0; edge < 4; edge++)
                {
                    var from = corners[edge];
                    var to = corners[(edge + 1) % 4];
                    if ((from.V < level) == (to.V < level)) continue;
                    var t = (level - from.V) / (to.V - from.V);
                    crossings.Add((from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t));
                }
                for (var pair = 0; pair + 1 < crossings.Count; pair += 2)
                    segments.Add(new FieldSegment(crossings[pair].X, crossings[pair].Y, crossings[pair + 1].X, crossings[pair + 1].Y));
            }
        }
        return segments;
    }

    public StemAndLeafDisplay StemAndLeaf(IReadOnlyList<double> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var finite = values.Where(double.IsFinite).ToList();
        if (finite.Count == 0) return new StemAndLeafDisplay(1, []);
        var largest = finite.Max(Math.Abs);
        var leafUnit = largest > 0 ? Math.Pow(10, Math.Floor(Math.Log10(largest)) - 1) : 1;
        var keyed = finite
            .Select(value => (Value: value, Units: (long)Math.Round(Math.Abs(value) / leafUnit, MidpointRounding.AwayFromZero)))
            .Select(entry => (Negative: entry.Value < 0, Stem: entry.Units / 10, Leaf: (int)(entry.Units % 10)))
            .ToList();
        var rows = new List<StemRow>();
        foreach (var negative in new[] { true, false })
        {
            var side = keyed.Where(entry => entry.Negative == negative).ToList();
            if (side.Count == 0) continue;
            var low = side.Min(entry => entry.Stem);
            var high = side.Max(entry => entry.Stem);
            var stems = Enumerable.Range(0, (int)Math.Min(high - low + 1, 200)).Select(offset => low + offset);
            if (negative) stems = stems.Reverse();
            rows.AddRange(stems.Select(stem => new StemRow(stem, negative,
                [.. side.Where(entry => entry.Stem == stem).Select(entry => entry.Leaf).Order()])));
        }
        return new StemAndLeafDisplay(leafUnit, rows);
    }

    public NetworkGraph Network(ChartData data)
    {
        ArgumentNullException.ThrowIfNull(data);
        var nodes = new List<string>();
        int Node(string name)
        {
            var index = nodes.FindIndex(node => string.Equals(node, name, StringComparison.Ordinal));
            if (index >= 0) return index;
            nodes.Add(name);
            return nodes.Count - 1;
        }
        foreach (var category in data.Categories) Node(category);
        var edges = new List<NetworkEdge>();
        foreach (var series in data.Series)
        {
            var from = Node(series.Name);
            for (var point = 0; point < series.Values.Count && point < data.Categories.Count; point++)
                if (double.IsFinite(series.Values[point]) && series.Values[point] != 0)
                    edges.Add(new NetworkEdge(from, Node(data.Categories[point]), Math.Abs(series.Values[point])));
        }
        return new NetworkGraph(nodes, edges);
    }
}
