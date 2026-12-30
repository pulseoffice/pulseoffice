namespace PulseOffice.Sheets;

public readonly record struct SparklinePoint(double X, double Y);

public readonly record struct SparklineArea(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;

    public SparklineArea Deflated(double by) => new(X + by, Y + by, Math.Max(0, Width - 2 * by), Math.Max(0, Height - 2 * by));
}

public abstract record SparklineMark(string? ColorHex);

public sealed record SparklineBlock(string? ColorHex, SparklineArea Area) : SparklineMark(ColorHex);

public sealed record SparklineTrace(string? ColorHex, double Thickness, IReadOnlyList<IReadOnlyList<SparklinePoint>> Figures) : SparklineMark(ColorHex);

public sealed record SparklineDot(string? ColorHex, SparklinePoint Centre, double Radius) : SparklineMark(ColorHex);

public interface ISparklineLayout
{
    IReadOnlyList<SparklineMark> Marks(SparklineArea bounds, SparklinePoints points, SparklineKind kind, SparklineStyle style);
}

public sealed class SparklineLayout(ISparklineBars bars) : ISparklineLayout
{
    private const double Inset = 2;
    private const double AxisThickness = 0.75;

    public SparklineLayout() : this(new SparklineBars())
    {
    }

    public IReadOnlyList<SparklineMark> Marks(SparklineArea bounds, SparklinePoints points, SparklineKind kind, SparklineStyle style)
    {
        ArgumentNullException.ThrowIfNull(points);
        ArgumentNullException.ThrowIfNull(style);
        if (points.IsEmpty) return [];

        var area = bounds.Deflated(Inset);
        if (area.Width <= Inset || area.Height <= Inset) return [];

        var marks = new List<SparklineMark>();
        if (style.ShowAxis && kind != SparklineKind.Stacked && Axis(area, points, style) is { } axis) marks.Add(axis);

        var highlights = HighlightsOf(points, style);
        if (kind == SparklineKind.Line) marks.AddRange(Line(area, points, style, highlights));
        else marks.AddRange(Blocks(area, points, kind, style, highlights));
        return marks;
    }

    private IEnumerable<SparklineMark> Blocks(SparklineArea area, SparklinePoints points, SparklineKind kind, SparklineStyle style, Highlights highlights)
    {
        var width = area.Width / Math.Max(1, points.Values.Count);
        var slots = area.Width - width;
        foreach (var bar in bars.Layout(points, kind, area.Y, area.Bottom))
            yield return new SparklineBlock(
                bar.Negative && (style.ShowNegative || kind == SparklineKind.Stacked) ? style.NegativeHex : highlights.At(points, bar.Index) ?? style.ColorHex,
                new SparklineArea(area.X + points.Position(bar.Index) * slots + width * 0.15, bar.Top, Math.Max(1, width * 0.7), bar.Bottom - bar.Top));
    }

    private SparklineTrace? Axis(SparklineArea area, SparklinePoints points, SparklineStyle style)
    {
        if (points.Minimum >= 0 || points.Maximum <= 0) return null;
        var span = Math.Max(1e-9, points.Maximum - points.Minimum);
        var y = Math.Floor(area.Bottom - (0 - points.Minimum) / span * area.Height) + 0.5;
        return new SparklineTrace(style.AxisHex, AxisThickness, [[new SparklinePoint(area.X, y), new SparklinePoint(area.Right, y)]]);
    }

    private IEnumerable<SparklineMark> Line(SparklineArea area, SparklinePoints points, SparklineStyle style, Highlights highlights)
    {
        var span = Math.Max(1e-9, points.Maximum - points.Minimum);
        SparklinePoint At(int index, double value) => new(
            area.X + area.Width * points.Position(index),
            area.Bottom - Math.Clamp((value - points.Minimum) / span, 0, 1) * area.Height);

        var figures = new List<IReadOnlyList<SparklinePoint>>();
        List<SparklinePoint>? open = null;
        for (var index = 0; index < points.Values.Count; index++)
        {
            if (points.Values[index] is not { } value)
            {
                if (!points.SpansGaps) open = null;
                continue;
            }
            if (open is null) figures.Add(open = []);
            open.Add(At(index, value));
        }
        yield return new SparklineTrace(style.ColorHex, style.LineWidth, figures);

        var radius = Math.Clamp(area.Height / 10, 1.5, 3);
        for (var index = 0; index < points.Values.Count; index++)
            if (points.Values[index] is { } value && (highlights.At(points, index) ?? (style.ShowMarkers ? style.MarkerHex : null)) is { } colour)
                yield return new SparklineDot(colour, At(index, value), radius);
    }

    private Highlights HighlightsOf(SparklinePoints points, SparklineStyle style)
    {
        var present = Enumerable.Range(0, points.Values.Count).Where(index => points.Values[index] is not null).ToList();
        var values = present.Select(index => points.Values[index]!.Value).ToList();
        return new Highlights(style, values.Max(), values.Min(), present[0], present[^1]);
    }

    private sealed record Highlights(SparklineStyle Style, double High, double Low, int First, int Last)
    {
        public string? At(SparklinePoints points, int index)
        {
            if (points.Values[index] is not { } value) return null;
            if (Style.ShowHighPoint && value >= High) return Style.HighHex ?? Style.MarkerHex;
            if (Style.ShowLowPoint && value <= Low) return Style.LowHex ?? Style.MarkerHex;
            if (Style.ShowNegative && value < 0) return Style.NegativeHex;
            if (Style.ShowFirstPoint && index == First) return Style.FirstHex ?? Style.MarkerHex;
            if (Style.ShowLastPoint && index == Last) return Style.LastHex ?? Style.MarkerHex;
            return null;
        }
    }
}
