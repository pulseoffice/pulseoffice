using System.Collections.Frozen;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets;

public enum SolverGoal { Maximum, Minimum, Value }

public enum ConstraintOperator { LessOrEqual, Equal, GreaterOrEqual, Integer, Binary, AllDifferent }

public enum SolverMethod { Nonlinear, Linear, Evolutionary }

public sealed record SolverArea(CellRange Range, string? Sheet = null);

public sealed record SolverOperand
{
    public double? Number { get; init; }

    public SolverArea? Area { get; init; }

    public string? Expression { get; init; }

    public static SolverOperand Of(double number) => new() { Number = number };

    public static SolverOperand Of(SolverArea area) => new() { Area = area };
}

public sealed record SolverModelConstraint(SolverArea Left, ConstraintOperator Operator, SolverOperand? Right = null)
{
    public bool ComparesValues => Operator is ConstraintOperator.LessOrEqual or ConstraintOperator.Equal or ConstraintOperator.GreaterOrEqual;
}

public sealed record SolverOptions
{
    public static SolverOptions Default { get; } = new();

    public int MaximumSeconds { get; init; } = 100;

    public int MaximumIterations { get; init; } = 10000;

    public double Precision { get; init; } = 1e-6;

    public double Convergence { get; init; } = 1e-4;

    public double IntegerTolerance { get; init; }

    public bool NonNegative { get; init; } = true;

    public bool AutomaticScaling { get; init; } = true;

    public bool CentralDerivatives { get; init; }

    public bool MultiStart { get; init; }

    public int PopulationSize { get; init; } = 100;

    public double MutationRate { get; init; } = 0.075;

    public int RandomSeed { get; init; }

    public int StallSeconds { get; init; } = 30;
}

public sealed record SolverModel
{
    public SolverArea? Objective { get; init; }

    public SolverGoal Goal { get; init; } = SolverGoal.Maximum;

    public double TargetValue { get; init; }

    public IReadOnlyList<SolverArea> Variables { get; init; } = [];

    public IReadOnlyList<SolverModelConstraint> Constraints { get; init; } = [];

    public SolverMethod Method { get; init; } = SolverMethod.Nonlinear;

    public SolverOptions Options { get; init; } = SolverOptions.Default;

    public IReadOnlyDictionary<string, string> OtherSettings { get; init; } = FrozenDictionary<string, string>.Empty;

    public bool IsEmpty => Objective is null && Variables.Count == 0 && Constraints.Count == 0;

    public bool SameAs(SolverModel? other) =>
        other is not null
        && Equals(Objective, other.Objective) && Goal == other.Goal && TargetValue.Equals(other.TargetValue)
        && Method == other.Method && Options == other.Options
        && Variables.SequenceEqual(other.Variables) && Constraints.SequenceEqual(other.Constraints)
        && OtherSettings.Count == other.OtherSettings.Count
        && OtherSettings.All(pair => other.OtherSettings.TryGetValue(pair.Key, out var value) && value == pair.Value);

    public SolverModel? Rewritten(Func<SolverArea, SolverArea?> move, Func<string, string> rewrite)
    {
        ArgumentNullException.ThrowIfNull(move);
        ArgumentNullException.ThrowIfNull(rewrite);
        var rewritten = this with
        {
            Objective = Objective is { } objective ? move(objective) : null,
            Variables = [.. Variables.Select(move).OfType<SolverArea>()],
            Constraints = [.. Constraints.Select(constraint => Rewritten(constraint, move, rewrite)).OfType<SolverModelConstraint>()],
        };
        return rewritten.SameAs(this) ? this : rewritten.IsEmpty ? null : rewritten;
    }

    private static SolverModelConstraint? Rewritten(SolverModelConstraint constraint, Func<SolverArea, SolverArea?> move, Func<string, string> rewrite)
    {
        if (move(constraint.Left) is not { } left) return null;
        if (constraint.Right is not { } right) return constraint with { Left = left };
        if (right.Expression is { } expression) return constraint with { Left = left, Right = new SolverOperand { Expression = rewrite(expression) } };
        if (right.Area is not { } area) return constraint with { Left = left };
        return move(area) is { } moved ? constraint with { Left = left, Right = SolverOperand.Of(moved) } : null;
    }
}
