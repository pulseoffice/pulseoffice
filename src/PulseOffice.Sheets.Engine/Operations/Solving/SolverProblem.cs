using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations.Solving;

public sealed record SolverRow(ConstraintOperator Operator, int Constraint)
{
    public const int ObjectiveTarget = -1;

    public bool IsEquality => Operator == ConstraintOperator.Equal;

    public double Sign => Operator == ConstraintOperator.GreaterOrEqual ? -1 : 1;
}

public sealed record SolverPoint(double[] Values, double Cost, double RawObjective, double[] Residuals, double[] Rights, SheetCell? Culprit)
{
    public bool IsValid => Culprit is null;
}

public sealed class SolverProblem
{
    private readonly CalculationEngine _engine;
    private readonly SolverRequest _request;
    private readonly Dictionary<SheetCell, int> _variableIndex = [];
    private readonly double[] _written;
    private SolverRun? _run;

    public SolverProblem(CalculationEngine engine, SolverRequest request)
    {
        _engine = engine ?? throw new ArgumentNullException(nameof(engine));
        _request = request ?? throw new ArgumentNullException(nameof(request));

        Dimension = request.Variables.Count;
        for (var index = 0; index < Dimension; index++) _variableIndex.TryAdd(request.Variables[index], index);

        Start = [.. request.Variables.Select(cell => engine.GetValue(cell).TryCoerceToNumber(out var number) ? number : 0)];
        _written = [.. Enumerable.Repeat(double.NaN, Dimension)];
        Lower = [.. Enumerable.Repeat(double.NegativeInfinity, Dimension)];
        Upper = [.. Enumerable.Repeat(double.PositiveInfinity, Dimension)];
        IsInteger = new bool[Dimension];

        var rows = new List<SolverRow>();
        var groups = new SortedDictionary<int, List<int>>();
        for (var index = 0; index < request.Constraints.Count; index++) Classify(request.Constraints[index], index, rows, groups);
        foreach (var group in groups.Values) Spread(group);

        if (request.Goal == SolverGoal.Value && request.Objective is not null) rows.Add(new SolverRow(ConstraintOperator.Equal, SolverRow.ObjectiveTarget));
        Rows = rows;
        DifferentGroups = [.. groups.Values];
        if (request.Options.NonNegative)
            for (var index = 0; index < Dimension; index++)
                if (double.IsNegativeInfinity(Lower[index])) Lower[index] = 0;
    }

    public SolverRequestCells Cells => new(_request.Objective, _request.Constraints);

    public int Dimension { get; }

    public double[] Start { get; }

    public double[] Lower { get; }

    public double[] Upper { get; }

    public bool[] IsInteger { get; }

    public IReadOnlyList<SolverRow> Rows { get; }

    public IReadOnlyList<IReadOnlyList<int>> DifferentGroups { get; }

    public SolverOptions Options => _request.Options;

    public double Direction => _request.Goal == SolverGoal.Maximum ? -1 : 1;

    public bool HasIntegers => IsInteger.Any(integer => integer);

    public bool HasCrossedBounds => Enumerable.Range(0, Dimension).Any(index => Lower[index] > Upper[index]);

    public void Attach(SolverRun run) => _run = run;

    public double[] Clamped(double[] point, double[]? lower = null, double[]? upper = null)
    {
        ArgumentNullException.ThrowIfNull(point);
        var clamped = new double[Dimension];
        for (var index = 0; index < Dimension; index++)
            clamped[index] = Math.Min(Math.Max(point[index], (lower ?? Lower)[index]), (upper ?? Upper)[index]);
        return clamped;
    }

    public double RawObjective(double[] point)
    {
        Write(point);
        return _request.Objective is { } cell && _engine.GetValue(cell).TryCoerceToNumber(out var value) ? value : double.NaN;
    }

    public SolverPoint Evaluate(double[] point)
    {
        ArgumentNullException.ThrowIfNull(point);
        Write(point);

        var raw = 0.0;
        if (_request.Objective is { } objective && !TryRead(objective, out raw)) return Invalid(point, objective);

        var residuals = new double[Rows.Count];
        var rights = new double[Rows.Count];
        for (var index = 0; index < Rows.Count; index++)
        {
            var row = Rows[index];
            if (row.Constraint == SolverRow.ObjectiveTarget)
            {
                residuals[index] = raw - _request.TargetValue;
                rights[index] = _request.TargetValue;
                continue;
            }

            var constraint = _request.Constraints[row.Constraint];
            if (!TryRead(constraint.Cell, out var left)) return Invalid(point, constraint.Cell);
            if (!TryRight(constraint, out var right)) return Invalid(point, constraint.Reference ?? constraint.Cell);
            residuals[index] = row.Sign * (left - right);
            rights[index] = right;
        }

        var cost = _request.Goal == SolverGoal.Value ? 0 : Direction * raw;
        var evaluated = new SolverPoint(point, cost, raw, residuals, rights, null);
        if (_run is { } run && IsFeasible(evaluated)) run.Offer(point, cost, raw);
        return evaluated;
    }

    public double Violation(SolverPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (!point.IsValid) return double.PositiveInfinity;
        var total = 0.0;
        for (var index = 0; index < Rows.Count; index++) total += Excess(point, index);
        for (var index = 0; index < Dimension; index++)
            total += Math.Max(Lower[index] - point.Values[index], 0) + Math.Max(point.Values[index] - Upper[index], 0);
        return total;
    }

    public bool IsFeasible(SolverPoint point)
    {
        ArgumentNullException.ThrowIfNull(point);
        if (!point.IsValid) return false;
        for (var index = 0; index < Rows.Count; index++)
            if (Excess(point, index) > Options.Precision * (1 + Math.Abs(point.Rights[index]))) return false;
        for (var index = 0; index < Dimension; index++)
        {
            var value = point.Values[index];
            var slack = Options.Precision * (1 + Math.Abs(value));
            if (value < Lower[index] - slack || value > Upper[index] + slack) return false;
            if (IsInteger[index] && value != Math.Round(value)) return false;
        }

        return DifferentGroups.All(group => group.Select(index => point.Values[index]).Distinct().Count() == group.Count);
    }

    public IReadOnlyList<SolverConstraintValue> Measure(double[] point)
    {
        Write(point);
        return [.. _request.Constraints.Select(constraint => new SolverConstraintValue(
            TryRead(constraint.Cell, out var left) ? left : double.NaN,
            constraint.ComparesValues && TryRight(constraint, out var right) ? right : double.NaN))];
    }

    private double Excess(SolverPoint point, int row) =>
        Rows[row].IsEquality ? Math.Abs(point.Residuals[row]) : Math.Max(point.Residuals[row], 0);

    private SolverPoint Invalid(double[] point, SheetCell culprit) =>
        new(point, double.PositiveInfinity, double.NaN, [], [], culprit);

    private bool TryRead(SheetCell cell, out double value) =>
        _engine.GetValue(cell).TryCoerceToNumber(out value) && double.IsFinite(value);

    private bool TryRight(SolverConstraint constraint, out double value)
    {
        if (constraint.Reference is { } reference) return TryRead(reference, out value);
        value = constraint.Value;
        if (constraint.Expression is not { } expression) return true;
        try
        {
            return _engine.EvaluateExpression("=" + expression.TrimStart('='), constraint.Cell) is [var single]
                && single.TryCoerceToNumber(out value) && double.IsFinite(value);
        }
        catch (Parsing.FormulaSyntaxException)
        {
            return false;
        }
    }

    private void Write(double[] point) => _engine.Batch(() =>
    {
        for (var index = 0; index < Dimension; index++)
        {
            if (_written[index].Equals(point[index])) continue;
            _written[index] = point[index];
            _engine.SetValue(_request.Variables[index], CellValue.Number(point[index]));
        }
    });

    private void Classify(SolverConstraint constraint, int index, List<SolverRow> rows, SortedDictionary<int, List<int>> groups)
    {
        var isVariable = _variableIndex.TryGetValue(constraint.Cell, out var variable);

        if (!constraint.ComparesValues)
        {
            if (!isVariable) return;
            IsInteger[variable] = true;
            if (constraint.Operator == ConstraintOperator.Binary) Narrow(variable, 0, 1);
            if (constraint.Operator != ConstraintOperator.AllDifferent) return;
            if (!groups.TryGetValue(constraint.Source, out var group)) groups[constraint.Source] = group = [];
            if (!group.Contains(variable)) group.Add(variable);
            return;
        }

        if (isVariable && ConstantRight(constraint) is { } bound)
            Narrow(variable,
                constraint.Operator == ConstraintOperator.LessOrEqual ? double.NegativeInfinity : bound,
                constraint.Operator == ConstraintOperator.GreaterOrEqual ? double.PositiveInfinity : bound);
        else
            rows.Add(new SolverRow(constraint.Operator, index));
    }

    private double? ConstantRight(SolverConstraint constraint)
    {
        if (constraint.Expression is not null) return null;
        if (constraint.Reference is not { } reference) return constraint.Value;
        if (_variableIndex.ContainsKey(reference) || _engine.Workbook.Sheets[reference.SheetIndex][reference.Address].HasFormula) return null;
        return TryRead(reference, out var value) ? value : null;
    }

    private void Spread(List<int> group)
    {
        foreach (var variable in group) Narrow(variable, 1, group.Count);
    }

    private void Narrow(int variable, double lower, double upper)
    {
        Lower[variable] = Math.Max(Lower[variable], lower);
        Upper[variable] = Math.Min(Upper[variable], upper);
    }
}
