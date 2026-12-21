namespace PulseOffice.Sheets.Engine.Operations.Solving;

internal sealed class PenalizedFunction
{
    private readonly SolverProblem _problem;
    private readonly double[] _lower;
    private readonly double[] _upper;
    private readonly double[] _rowScales;
    private readonly double[] _multipliers;
    private double _costScale = 1;

    public PenalizedFunction(SolverProblem problem, double[] lower, double[] upper)
    {
        _problem = problem;
        _lower = lower;
        _upper = upper;
        _rowScales = [.. problem.Rows.Select(_ => 1.0)];
        _multipliers = new double[problem.Rows.Count];
    }

    public double Penalty { get; private set; } = 10;

    public bool IgnoresCost { get; set; }

    public IReadOnlyList<double> Multipliers =>
        [.. _multipliers.Select((multiplier, row) => multiplier * _costScale / _rowScales[row])];

    public void Scale(SolverPoint point)
    {
        if (!_problem.Options.AutomaticScaling) return;
        var (cost, rows) = Slopes(point);
        _costScale = Math.Max(1, cost.Select(Math.Abs).DefaultIfEmpty().Max());
        for (var row = 0; row < _rowScales.Length; row++) _rowScales[row] = Math.Max(1, rows[row].Select(Math.Abs).DefaultIfEmpty().Max());
    }

    public double Value(SolverPoint point)
    {
        if (!point.IsValid) return double.PositiveInfinity;
        var total = IgnoresCost ? 0 : point.Cost / _costScale;
        for (var row = 0; row < _multipliers.Length; row++)
        {
            var residual = point.Residuals[row] / _rowScales[row];
            if (_problem.Rows[row].IsEquality)
            {
                total += _multipliers[row] * residual + Penalty / 2 * residual * residual;
                continue;
            }

            var shifted = Math.Max(0, residual + _multipliers[row] / Penalty);
            total += Penalty / 2 * (shifted * shifted - Square(_multipliers[row] / Penalty));
        }

        return total;
    }

    public double[] Gradient(SolverPoint point)
    {
        var (cost, rows) = Slopes(point);
        var gradient = new double[_problem.Dimension];
        if (!IgnoresCost)
            for (var index = 0; index < gradient.Length; index++) gradient[index] = cost[index] / _costScale;
        for (var row = 0; row < _multipliers.Length; row++)
        {
            var weight = _multipliers[row] + Penalty * point.Residuals[row] / _rowScales[row];
            if (!_problem.Rows[row].IsEquality) weight = Math.Max(0, weight);
            if (weight == 0) continue;
            for (var index = 0; index < gradient.Length; index++) gradient[index] += weight * rows[row][index] / _rowScales[row];
        }

        return gradient;
    }

    public (double[] Cost, double[][] Rows) Slopes(SolverPoint point)
    {
        var cost = new double[_problem.Dimension];
        var rows = _problem.Rows.Select(_ => new double[_problem.Dimension]).ToArray();
        for (var index = 0; index < _problem.Dimension; index++)
        {
            if (_lower[index] >= _upper[index]) continue;
            var (after, ahead) = Shifted(point, index, 1);
            var (before, behind) = _problem.Options.CentralDerivatives || !after.IsValid || ahead <= 0 ? Shifted(point, index, -1) : (point, 0.0);
            if (!after.IsValid) (after, ahead) = (point, 0);
            if (!before.IsValid) (before, behind) = (point, 0);
            var span = ahead + behind;
            if (span <= 0) continue;
            cost[index] = (after.Cost - before.Cost) / span;
            for (var row = 0; row < rows.Length; row++) rows[row][index] = (after.Residuals[row] - before.Residuals[row]) / span;
        }

        return (cost, rows);
    }

    public void Update(SolverPoint point, bool improved)
    {
        for (var row = 0; row < _multipliers.Length; row++)
        {
            var moved = _multipliers[row] + Penalty * point.Residuals[row] / _rowScales[row];
            _multipliers[row] = _problem.Rows[row].IsEquality ? moved : Math.Max(0, moved);
        }

        if (!improved) Penalty = Math.Min(Penalty * 10, 1e9);
    }

    private (SolverPoint Point, double Distance) Shifted(SolverPoint point, int index, int direction)
    {
        var step = (_problem.Options.CentralDerivatives ? 1e-5 : 1.5e-8) * Math.Max(1, Math.Abs(point.Values[index]));
        double[] moved = [.. point.Values];
        moved[index] = Math.Clamp(moved[index] + direction * step, _lower[index], _upper[index]);
        var distance = Math.Abs(moved[index] - point.Values[index]);
        return distance == 0 ? (point, 0) : (_problem.Evaluate(moved), distance);
    }

    private double Square(double value) => value * value;
}
