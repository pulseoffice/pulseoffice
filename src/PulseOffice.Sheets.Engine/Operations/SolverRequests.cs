using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

public enum SolverFault
{
    None, ObjectiveReference, ObjectiveFormula, VariablesReference, VariablesFormula, TooManyVariables, TooManyConstraints,
    ConstraintReference, ConstraintShape, ConstraintVariables, ConstraintDifferent, NothingToSolve,
}

public sealed record SolverRequestReading(SolverRequest? Request, SolverFault Fault = SolverFault.None, int Constraint = -1);

public interface ISolverRequests
{
    SolverRequestReading Read(Workbook workbook, int sheetIndex, SolverModel model);
}

public sealed class SolverRequests : ISolverRequests
{
    public const int MaximumVariables = 500;
    public const int MaximumConstraints = 2000;

    public SolverRequestReading Read(Workbook workbook, int sheetIndex, SolverModel model)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(model);

        SheetCell? objective = null;
        if (model.Objective is { } goal)
        {
            if (!goal.Range.IsSingleCell || Sheet(workbook, goal, sheetIndex) is not { } sheet) return Failed(SolverFault.ObjectiveReference);
            objective = new SheetCell(sheet, goal.Range.Start);
            if (!workbook.Sheets[sheet][goal.Range.Start].HasFormula) return Failed(SolverFault.ObjectiveFormula);
        }
        else if (model.Goal == SolverGoal.Value || model.Constraints.Count == 0) return Failed(SolverFault.ObjectiveReference);

        if (model.Variables.Count == 0) return Failed(SolverFault.VariablesReference);
        if (model.Variables.Sum(area => area.Range.CellCount) > MaximumVariables) return Failed(SolverFault.TooManyVariables);
        var variables = new List<SheetCell>();
        foreach (var area in model.Variables)
        {
            if (Cells(workbook, area, sheetIndex) is not { } cells) return Failed(SolverFault.VariablesReference);
            variables.AddRange(cells.Where(cell => !variables.Contains(cell)));
        }

        if (variables.Any(cell => workbook.Sheets[cell.SheetIndex][cell.Address].HasFormula)) return Failed(SolverFault.VariablesFormula);

        var known = variables.ToHashSet();
        var constraints = new List<SolverConstraint>();
        for (var index = 0; index < model.Constraints.Count; index++)
        {
            var fault = Add(workbook, sheetIndex, model.Constraints[index], index, known, constraints);
            if (fault != SolverFault.None) return Failed(fault, index);
        }

        return new SolverRequestReading(new SolverRequest
        {
            Objective = objective,
            Variables = variables,
            Goal = model.Goal,
            TargetValue = model.TargetValue,
            Constraints = constraints,
            Method = model.Method,
            Options = model.Options,
        });
    }

    private SolverFault Add(Workbook workbook, int sheetIndex, SolverModelConstraint constraint, int index, HashSet<SheetCell> variables, List<SolverConstraint> constraints)
    {
        if (constraints.Count + constraint.Left.Range.CellCount > MaximumConstraints) return SolverFault.TooManyConstraints;
        if (Cells(workbook, constraint.Left, sheetIndex) is not { } left) return SolverFault.ConstraintReference;
        if (!constraint.ComparesValues)
        {
            if (!left.All(variables.Contains)) return SolverFault.ConstraintVariables;
            if (constraint.Operator == ConstraintOperator.AllDifferent && left.Count < 2) return SolverFault.ConstraintDifferent;
            constraints.AddRange(left.Select(cell => new SolverConstraint(cell, constraint.Operator) { Source = index }));
            return SolverFault.None;
        }

        if (constraint.Right?.Area is not { } area)
        {
            constraints.AddRange(left.Select(cell => new SolverConstraint(cell, constraint.Operator, constraint.Right?.Number ?? 0)
            {
                Expression = constraint.Right?.Expression, Source = index,
            }));
            return SolverFault.None;
        }

        if (area.Range.CellCount > MaximumConstraints) return SolverFault.ConstraintShape;
        if (Cells(workbook, area, sheetIndex) is not { } right) return SolverFault.ConstraintReference;
        var single = right.Count == 1;
        if (!single && (area.Range.RowCount != constraint.Left.Range.RowCount || area.Range.ColumnCount != constraint.Left.Range.ColumnCount)) return SolverFault.ConstraintShape;
        constraints.AddRange(left.Select((cell, position) => new SolverConstraint(cell, constraint.Operator) { Reference = right[single ? 0 : position], Source = index }));
        return SolverFault.None;
    }

    private SolverRequestReading Failed(SolverFault fault, int constraint = -1) => new(null, fault, constraint);

    private int? Sheet(Workbook workbook, SolverArea area, int sheetIndex) =>
        area.Sheet is not { } name ? sheetIndex : workbook.FindSheet(name) is { } sheet ? workbook.IndexOf(sheet) : null;

    private List<SheetCell>? Cells(Workbook workbook, SolverArea area, int sheetIndex) =>
        Sheet(workbook, area, sheetIndex) is { } sheet ? [.. area.Range.Cells().Select(address => new SheetCell(sheet, address))] : null;
}
