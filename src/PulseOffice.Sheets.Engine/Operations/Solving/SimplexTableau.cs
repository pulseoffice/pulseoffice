namespace PulseOffice.Sheets.Engine.Operations.Solving;

public enum SimplexResult { Optimal, Infeasible, Unbounded, Interrupted }

public sealed class SimplexTableau
{
    private const double Tiny = 1e-9;
    private const int StalledPivots = 40;

    private readonly double[][] _cells;
    private readonly double[] _rights;
    private readonly double[] _reduced;
    private readonly int[] _basis;
    private readonly double[] _flip;
    private readonly int[] _identity;
    private readonly bool[] _artificial;
    private readonly int _structural;

    public SimplexTableau(double[][] rows, double[] rights, bool[] equality)
    {
        ArgumentNullException.ThrowIfNull(rows);
        ArgumentNullException.ThrowIfNull(rights);
        ArgumentNullException.ThrowIfNull(equality);

        var count = rows.Length;
        _structural = count == 0 ? 0 : rows[0].Length;
        _flip = [.. rights.Select(right => right < 0 ? -1.0 : 1.0)];
        var slacks = equality.Count(equal => !equal);
        var artificials = Enumerable.Range(0, count).Count(row => equality[row] || _flip[row] < 0);
        Width = _structural + slacks + artificials;
        _cells = [.. Enumerable.Range(0, count).Select(_ => new double[Width])];
        _rights = [.. rights.Select(Math.Abs)];
        _basis = new int[count];
        _identity = new int[count];
        _artificial = new bool[Width];
        _reduced = new double[Width];

        var slack = _structural;
        var artificial = _structural + slacks;
        for (var row = 0; row < count; row++)
        {
            for (var column = 0; column < _structural; column++) _cells[row][column] = _flip[row] * rows[row][column];
            if (!equality[row])
            {
                _cells[row][slack] = _flip[row];
                _identity[row] = slack++;
            }

            if (equality[row] || _flip[row] < 0)
            {
                _cells[row][artificial] = 1;
                _artificial[artificial] = true;
                _identity[row] = artificial++;
            }

            _basis[row] = _identity[row];
        }
    }

    public int Width { get; }

    public int Height => _cells.Length;

    public SimplexResult Solve(double[] costs, Func<bool> step)
    {
        ArgumentNullException.ThrowIfNull(costs);
        ArgumentNullException.ThrowIfNull(step);

        if (_artificial.Any(artificial => artificial))
        {
            Price([.. _artificial.Select(artificial => artificial ? 1.0 : 0.0)]);
            if (Iterate(step) == SimplexResult.Interrupted) return SimplexResult.Interrupted;
            var remaining = Enumerable.Range(0, Height).Where(row => _artificial[_basis[row]]).Sum(row => _rights[row]);
            if (remaining > 1e-7 * (1 + _rights.DefaultIfEmpty().Max())) return SimplexResult.Infeasible;
            ExpelArtificials();
        }

        var priced = new double[Width];
        costs.CopyTo(priced, 0);
        Price(priced);
        return Iterate(step);
    }

    public double Value(int column)
    {
        var row = Array.IndexOf(_basis, column);
        return row < 0 ? 0 : _rights[row];
    }

    public double Dual(int row) => -_reduced[_identity[row]] * _flip[row];

    public (double Decrease, double Increase) CostRange(int column, int twin)
    {
        var row = Array.IndexOf(_basis, column);
        if (row < 0) return (Math.Max(_reduced[column], 0), double.PositiveInfinity);
        double decrease = double.PositiveInfinity, increase = double.PositiveInfinity;
        for (var other = 0; other < Width; other++)
        {
            if (other == column || other == twin || _artificial[other] || Array.IndexOf(_basis, other) >= 0) continue;
            var entry = _cells[row][other];
            if (Math.Abs(entry) < Tiny) continue;
            var ratio = Math.Max(_reduced[other], 0) / Math.Abs(entry);
            if (entry > 0) increase = Math.Min(increase, ratio);
            else decrease = Math.Min(decrease, ratio);
        }

        return (decrease, increase);
    }

    public (double Decrease, double Increase) RightRange(int row)
    {
        double decrease = double.PositiveInfinity, increase = double.PositiveInfinity;
        for (var other = 0; other < Height; other++)
        {
            if (_artificial[_basis[other]]) continue;
            var entry = _cells[other][_identity[row]];
            if (Math.Abs(entry) < Tiny) continue;
            var ratio = Math.Max(_rights[other], 0) / Math.Abs(entry);
            if (entry > 0) decrease = Math.Min(decrease, ratio);
            else increase = Math.Min(increase, ratio);
        }

        return _flip[row] > 0 ? (decrease, increase) : (increase, decrease);
    }

    private void Price(double[] costs)
    {
        costs.CopyTo(_reduced, 0);
        for (var row = 0; row < Height; row++)
        {
            var cost = costs[_basis[row]];
            if (cost == 0) continue;
            for (var column = 0; column < Width; column++) _reduced[column] -= cost * _cells[row][column];
        }
    }

    private SimplexResult Iterate(Func<bool> step)
    {
        var stalled = 0;
        while (true)
        {
            var entering = Entering(stalled > StalledPivots);
            if (entering < 0) return SimplexResult.Optimal;
            var leaving = Leaving(entering);
            if (leaving < 0) return SimplexResult.Unbounded;
            if (!step()) return SimplexResult.Interrupted;
            stalled = _rights[leaving] <= Tiny ? stalled + 1 : 0;
            Pivot(leaving, entering);
        }
    }

    private int Entering(bool first)
    {
        var chosen = -1;
        var best = -Tiny;
        for (var column = 0; column < Width; column++)
        {
            if (_artificial[column] || _reduced[column] >= best) continue;
            chosen = column;
            if (first) return chosen;
            best = _reduced[column];
        }

        return chosen;
    }

    private int Leaving(int entering)
    {
        var chosen = -1;
        var least = double.PositiveInfinity;
        for (var row = 0; row < Height; row++)
        {
            var entry = _cells[row][entering];
            if (_artificial[_basis[row]] && _rights[row] <= Tiny && Math.Abs(entry) > Tiny) return row;
            if (entry <= Tiny) continue;
            var ratio = _rights[row] / entry;
            if (ratio > least + Tiny || ratio > least - Tiny && chosen >= 0 && _basis[row] > _basis[chosen]) continue;
            least = Math.Min(ratio, least);
            chosen = row;
        }

        return chosen;
    }

    private void ExpelArtificials()
    {
        for (var row = 0; row < Height; row++)
        {
            if (!_artificial[_basis[row]]) continue;
            var column = Array.FindIndex(_cells[row], 0, Width, entry => Math.Abs(entry) > 1e-7);
            while (column >= 0 && _artificial[column])
                column = column + 1 < Width ? Array.FindIndex(_cells[row], column + 1, entry => Math.Abs(entry) > 1e-7) : -1;
            if (column >= 0) Pivot(row, column);
        }
    }

    private void Pivot(int leaving, int entering)
    {
        var pivotRow = _cells[leaving];
        var pivot = pivotRow[entering];
        for (var column = 0; column < Width; column++) pivotRow[column] /= pivot;
        _rights[leaving] /= pivot;

        for (var row = 0; row < Height; row++)
        {
            if (row == leaving) continue;
            var factor = _cells[row][entering];
            if (factor == 0) continue;
            var target = _cells[row];
            for (var column = 0; column < Width; column++) target[column] -= factor * pivotRow[column];
            target[entering] = 0;
            _rights[row] -= factor * _rights[leaving];
            if (Math.Abs(_rights[row]) < 1e-12) _rights[row] = 0;
        }

        var reduced = _reduced[entering];
        for (var column = 0; column < Width; column++) _reduced[column] -= reduced * pivotRow[column];
        _reduced[entering] = 0;
        _basis[leaving] = entering;
    }
}
