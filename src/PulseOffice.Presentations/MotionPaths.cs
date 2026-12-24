using System.Globalization;

namespace PulseOffice.Presentations;

public readonly record struct MotionPoint(double X, double Y)
{
    public static (double X, double Y) operator -(MotionPoint left, MotionPoint right) => (left.X - right.X, left.Y - right.Y);
}

public interface IMotionPaths
{
    IReadOnlyList<MotionPoint> Points(AnimationEffect effect);

    MotionPoint At(AnimationEffect effect, double progress);

    string Line(MotionPoint end);

    string Polyline(IReadOnlyList<MotionPoint> points);

    IReadOnlyList<MotionPoint> EndingAt(IReadOnlyList<MotionPoint> points, MotionPoint end);

    string Reversed(AnimationEffect effect);
}

public sealed class MotionPaths(IMotionPathShapes shapes) : IMotionPaths
{
    public MotionPaths() : this(new MotionPathShapes())
    {
    }

    private const int CurveSamples = 24;
    private const double DefaultDrop = 0.25;

    public IReadOnlyList<MotionPoint> Points(AnimationEffect effect)
    {
        ArgumentNullException.ThrowIfNull(effect);
        if (effect.MotionPath is { Length: > 0 } path && Parse(path) is { Count: > 1 } parsed) return parsed;
        if (effect.Preset != "line" && shapes.PathOf(effect.Preset) is { } shape && Parse(shape) is { Count: > 1 } drawn) return drawn;
        return effect.Preset == "curve"
            ? [.. Enumerable.Range(0, CurveSamples + 1).Select(step => (double)step / CurveSamples)
                .Select(t => new MotionPoint(0.2 * Math.Sin(t * Math.PI), DefaultDrop * t))]
            : [new MotionPoint(0, 0), new MotionPoint(0, DefaultDrop)];
    }

    public MotionPoint At(AnimationEffect effect, double progress)
    {
        var points = Points(effect);
        var lengths = new double[points.Count];
        for (var index = 1; index < points.Count; index++)
            lengths[index] = lengths[index - 1] + Distance(points[index - 1], points[index]);
        var total = lengths[^1];
        if (total <= 0) return points[0];
        var wanted = Math.Clamp(progress, 0, 1) * total;
        var segment = 1;
        while (segment < points.Count - 1 && lengths[segment] < wanted) segment++;
        var span = lengths[segment] - lengths[segment - 1];
        var t = span <= 0 ? 0 : (wanted - lengths[segment - 1]) / span;
        var (from, to) = (points[segment - 1], points[segment]);
        return new MotionPoint(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);
    }

    public string Line(MotionPoint end) =>
        string.Create(CultureInfo.InvariantCulture, $"M 0 0 L {Math.Round(end.X, 5)} {Math.Round(end.Y, 5)} E");

    public string Polyline(IReadOnlyList<MotionPoint> points)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count == 0) return Line(new MotionPoint(0, 0));
        var text = new System.Text.StringBuilder();
        for (var index = 0; index < points.Count; index++)
            text.Append(CultureInfo.InvariantCulture, $"{(index == 0 ? "M" : "L")} {Math.Round(points[index].X, 5)} {Math.Round(points[index].Y, 5)} ");
        return text.Append('E').ToString();
    }

    public IReadOnlyList<MotionPoint> EndingAt(IReadOnlyList<MotionPoint> points, MotionPoint end)
    {
        ArgumentNullException.ThrowIfNull(points);
        if (points.Count < 2) return [points.Count == 1 ? points[0] : new MotionPoint(0, 0), end];
        var start = points[0];
        var last = points[^1];
        var (left, top, right, bottom) = (points.Min(p => p.X), points.Min(p => p.Y), points.Max(p => p.X), points.Max(p => p.Y));
        var extent = Math.Max(right - left, bottom - top);
        if (Distance(start, last) <= extent * ClosedTolerance) return Resized(points, start, end - last, (left, top, right, bottom));
        var (fromX, fromY) = (last.X - start.X, last.Y - start.Y);
        var (toX, toY) = (end.X - start.X, end.Y - start.Y);
        var squared = fromX * fromX + fromY * fromY;
        var cos = (fromX * toX + fromY * toY) / squared;
        var sin = (fromX * toY - fromY * toX) / squared;
        return [.. points.Select(point => (point.X - start.X, point.Y - start.Y))
            .Select(offset => new MotionPoint(start.X + offset.Item1 * cos - offset.Item2 * sin, start.Y + offset.Item1 * sin + offset.Item2 * cos))];
    }

    public string Reversed(AnimationEffect effect) => Polyline([.. Points(effect).Reverse()]);

    private const double ClosedTolerance = 0.02;

    private List<MotionPoint> Resized(IReadOnlyList<MotionPoint> points, MotionPoint anchor, (double X, double Y) drag, (double Left, double Top, double Right, double Bottom) box)
    {
        double Factor(double low, double high, double origin, double delta)
        {
            var far = Math.Abs(high - origin) >= Math.Abs(low - origin) ? high : low;
            var span = far - origin;
            return Math.Abs(span) < 1e-9 ? 1 : Math.Max(0.05, (span + delta) / span);
        }
        var scaleX = Factor(box.Left, box.Right, anchor.X, drag.X);
        var scaleY = Factor(box.Top, box.Bottom, anchor.Y, drag.Y);
        return [.. points.Select(point => new MotionPoint(anchor.X + (point.X - anchor.X) * scaleX, anchor.Y + (point.Y - anchor.Y) * scaleY))];
    }

    private static double Distance(MotionPoint a, MotionPoint b) => Math.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Y - a.Y) * (b.Y - a.Y));

    private List<MotionPoint>? Parse(string path)
    {
        var tokens = path.Replace(",", " ", StringComparison.Ordinal).Split(' ', StringSplitOptions.RemoveEmptyEntries);
        var points = new List<MotionPoint>();
        var current = new MotionPoint(0, 0);
        var command = 'M';
        var index = 0;
        while (index < tokens.Length)
        {
            if (tokens[index].Length == 1 && char.IsLetter(tokens[index][0]))
            {
                command = char.ToUpperInvariant(tokens[index][0]);
                var relative = char.IsLower(tokens[index][0]);
                index++;
                if (command is 'E' or 'Z') break;
                if (relative) return null;
                continue;
            }
            var needed = command == 'C' ? 6 : 2;
            if (index + needed > tokens.Length) return null;
            var values = new double[needed];
            for (var at = 0; at < needed; at++)
                if (!double.TryParse(tokens[index + at], NumberStyles.Float, CultureInfo.InvariantCulture, out values[at])) return null;
            index += needed;
            if (command == 'C')
            {
                var start = current;
                for (var step = 1; step <= CurveSamples; step++)
                {
                    var t = (double)step / CurveSamples;
                    var u = 1 - t;
                    points.Add(new MotionPoint(
                        u * u * u * start.X + 3 * u * u * t * values[0] + 3 * u * t * t * values[2] + t * t * t * values[4],
                        u * u * u * start.Y + 3 * u * u * t * values[1] + 3 * u * t * t * values[3] + t * t * t * values[5]));
                }
                current = points[^1];
            }
            else
            {
                current = new MotionPoint(values[0], values[1]);
                points.Add(current);
            }
        }
        return points;
    }
}

public static class MotionPathPresets
{
    public const string Custom = "ooxml-0";
}
