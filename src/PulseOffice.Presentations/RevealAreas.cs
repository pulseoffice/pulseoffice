namespace PulseOffice.Presentations;

public sealed record RevealArea(IReadOnlyList<IReadOnlyList<(double X, double Y)>> Polygons, bool EvenOdd = false);

public interface IRevealAreas
{
    RevealArea? Of(RevealShape shape, double amount, string? direction);
}

public sealed class RevealAreas : IRevealAreas
{
    private const int Bands = 6;
    private const int Bars = 40;
    private const int Cells = 10;
    private const int Grains = 16;
    private const int Segments = 48;

    public RevealArea? Of(RevealShape shape, double amount, string? direction)
    {
        var a = Math.Clamp(amount, 0, 1);
        var way = direction ?? string.Empty;
        if (shape == RevealShape.Whole) return null;
        if (shape == RevealShape.Peek) return new([Rect(0, 0, 1, 1)]);
        return shape switch
        {
            RevealShape.Wipe => new([Wipe(a, way)]),
            RevealShape.Blinds => new(Blinds(a, Vertical(way))),
            RevealShape.Checkerboard => new(Checkerboard(a, way.Contains("downward", StringComparison.Ordinal))),
            RevealShape.RandomBars => new(Scattered(a, Bars, Vertical(way))),
            RevealShape.Dissolve => new(Grained(a)),
            RevealShape.Strips => new([Diagonal(a, way)]),
            RevealShape.Split => Split(a, way),
            RevealShape.Box => Centred(a, Outward(way), Box),
            RevealShape.Circle => Centred(a, Outward(way), Circle),
            RevealShape.Diamond => Centred(a, Outward(way), Diamond),
            RevealShape.Plus => Plus(a, Outward(way)),
            RevealShape.Wedge => new([Sector(-Math.PI * a, Math.PI * a)]),
            RevealShape.Wheel => new([Sector(0, 2 * Math.PI * a)]),
            _ => null,
        };
    }

    private bool Vertical(string way) => way.Contains("vertical", StringComparison.Ordinal);

    private bool Outward(string way) => way.EndsWith("out", StringComparison.Ordinal);

    private IReadOnlyList<(double X, double Y)> Rect(double left, double top, double right, double bottom) =>
        [(left, top), (right, top), (right, bottom), (left, bottom)];

    private IReadOnlyList<(double X, double Y)> Wipe(double a, string way) =>
        way.Contains("left", StringComparison.Ordinal) ? Rect(0, 0, a, 1)
        : way.Contains("right", StringComparison.Ordinal) ? Rect(1 - a, 0, 1, 1)
        : way.Contains("top", StringComparison.Ordinal) ? Rect(0, 0, 1, a)
        : Rect(0, 1 - a, 1, 1);

    private IReadOnlyList<IReadOnlyList<(double X, double Y)>> Blinds(double a, bool vertical) =>
        [.. Enumerable.Range(0, Bands).Select(band =>
        {
            var start = (double)band / Bands;
            var end = start + a / Bands;
            return vertical ? Rect(start, 0, end, 1) : Rect(0, start, 1, end);
        })];

    private IReadOnlyList<IReadOnlyList<(double X, double Y)>> Checkerboard(double a, bool downward)
    {
        var cell = 1.0 / Cells;
        var pieces = new List<IReadOnlyList<(double X, double Y)>>();
        for (var row = 0; row < Cells; row++)
            for (var pair = -1; pair < Cells / 2 + 1; pair++)
            {
                var start = pair * 2 * cell + (row % 2) * cell;
                var end = Math.Min(1, start + 2 * cell * a);
                var from = Math.Max(0, start);
                if (end <= from) continue;
                var across = (row * cell, (row + 1) * cell);
                pieces.Add(downward ? Rect(across.Item1, from, across.Item2, end) : Rect(from, across.Item1, end, across.Item2));
            }
        return pieces;
    }

    private IReadOnlyList<IReadOnlyList<(double X, double Y)>> Scattered(double a, int count, bool vertical)
    {
        var shown = (int)Math.Round(a * count);
        return [.. Enumerable.Range(0, count).Where(index => Rank(index, count) < shown).Select(index =>
        {
            var start = (double)index / count;
            var end = (index + 1.0) / count;
            return vertical ? Rect(start, 0, end, 1) : Rect(0, start, 1, end);
        })];
    }

    private IReadOnlyList<IReadOnlyList<(double X, double Y)>> Grained(double a)
    {
        var count = Grains * Grains;
        var shown = (int)Math.Round(a * count);
        var size = 1.0 / Grains;
        return [.. Enumerable.Range(0, count).Where(index => Rank(index, count) < shown)
            .Select(index => Rect(index % Grains * size, index / Grains * size, (index % Grains + 1) * size, (index / Grains + 1) * size))];
    }

    private int Rank(int index, int count) => (int)((index * 7919L + 104729L) % count);

    private IReadOnlyList<(double X, double Y)> Diagonal(double a, string way)
    {
        var reach = 2 * a;
        var fromRight = way.StartsWith("right", StringComparison.Ordinal);
        var fromBottom = way.EndsWith("top", StringComparison.Ordinal);
        (double X, double Y) Place(double x, double y) => (fromRight ? 1 - x : x, fromBottom ? 1 - y : y);
        IReadOnlyList<(double X, double Y)> points = reach <= 1
            ? [Place(0, 0), Place(reach, 0), Place(0, reach)]
            : [Place(0, 0), Place(1, 0), Place(1, reach - 1), Place(reach - 1, 1), Place(0, 1)];
        return points;
    }

    private RevealArea Split(double a, string way)
    {
        var vertical = Vertical(way);
        var half = a / 2;
        if (Outward(way))
            return new([vertical ? Rect(0.5 - half, 0, 0.5 + half, 1) : Rect(0, 0.5 - half, 1, 0.5 + half)]);
        return new(vertical
            ? [Rect(0, 0, half, 1), Rect(1 - half, 0, 1, 1)]
            : [Rect(0, 0, 1, half), Rect(0, 1 - half, 1, 1)]);
    }

    private RevealArea Centred(double a, bool outward, Func<double, IReadOnlyList<(double X, double Y)>> shape) =>
        outward ? new([shape(a)]) : new([Rect(0, 0, 1, 1), shape(1 - a)], EvenOdd: true);

    private IReadOnlyList<(double X, double Y)> Box(double r) => Rect(0.5 - r / 2, 0.5 - r / 2, 0.5 + r / 2, 0.5 + r / 2);

    private IReadOnlyList<(double X, double Y)> Diamond(double r) => [(0.5, 0.5 - r), (0.5 + r, 0.5), (0.5, 0.5 + r), (0.5 - r, 0.5)];

    private IReadOnlyList<(double X, double Y)> Circle(double r)
    {
        var radius = r * Math.Sqrt(0.5);
        return [.. Enumerable.Range(0, Segments).Select(step =>
        {
            var angle = 2 * Math.PI * step / Segments;
            return (0.5 + radius * Math.Cos(angle), 0.5 + radius * Math.Sin(angle));
        })];
    }

    private RevealArea Plus(double a, bool outward)
    {
        var r = (outward ? a : 1 - a) / 2;
        IReadOnlyList<(double X, double Y)> cross =
        [
            (0.5 - r, 0), (0.5 + r, 0), (0.5 + r, 0.5 - r), (1, 0.5 - r), (1, 0.5 + r), (0.5 + r, 0.5 + r),
            (0.5 + r, 1), (0.5 - r, 1), (0.5 - r, 0.5 + r), (0, 0.5 + r), (0, 0.5 - r), (0.5 - r, 0.5 - r),
        ];
        return outward ? new([cross]) : new([Rect(0, 0, 1, 1), cross], EvenOdd: true);
    }

    private IReadOnlyList<(double X, double Y)> Sector(double from, double to)
    {
        if (to - from >= 2 * Math.PI - 1e-9) return Rect(0, 0, 1, 1);
        var steps = Math.Max(2, (int)Math.Ceiling(Segments * (to - from) / (2 * Math.PI)));
        var points = new List<(double X, double Y)> { (0.5, 0.5) };
        for (var step = 0; step <= steps; step++)
        {
            var angle = from + (to - from) * step / steps - Math.PI / 2;
            points.Add((0.5 + Math.Cos(angle), 0.5 + Math.Sin(angle)));
        }
        return points;
    }
}
