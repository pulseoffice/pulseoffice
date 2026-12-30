using System.Globalization;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.UI.Dialogs;

namespace PulseOffice.Sheets.UI.Analysis;

public sealed record SolverConstraintRow(string Cell, ConstraintOperator Operator, string Value)
{
    public bool NeedsValue => Operator is ConstraintOperator.LessOrEqual or ConstraintOperator.Equal or ConstraintOperator.GreaterOrEqual;

    public bool IsBlank => Cell.Trim().Length == 0 && (!NeedsValue || Value.Trim().Length == 0);
}

public sealed record SolverDraft(
    string Objective, SolverGoal Goal, double Target, string Variables, IReadOnlyList<SolverConstraintRow> Constraints,
    SolverMethod Method, SolverOptions Options)
{
    public IReadOnlyDictionary<string, string> OtherSettings { get; init; } = new Dictionary<string, string>();

    public bool IsBlank => Objective.Trim().Length == 0 && Variables.Trim().Length == 0 && Constraints.All(row => row.IsBlank);
}

public sealed record SolverDraftReading(SolverModel? Model, SolverRequest? Request, string? Problem);

public interface ISolverDrafts
{
    SolverDraft Of(Workbook workbook, int sheetIndex, SolverModel? model, string suggestedObjective);

    SolverDraftReading Read(Workbook workbook, int sheetIndex, SolverDraft draft);

    bool IsOperand(Workbook workbook, int sheetIndex, string text);
}

public sealed class SolverDrafts(
    ISheetReferenceReader reader, ISheetRangeReferences references, ISolverRequests requests, IFormulaLocalization formulas, ITextCatalog texts) : ISolverDrafts
{
    private readonly Engine.Parsing.SheetNameQuoting _quoting = new();

    public SolverDraft Of(Workbook workbook, int sheetIndex, SolverModel? model, string suggestedObjective)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        if (model is null) return new SolverDraft(suggestedObjective, SolverGoal.Maximum, 0, string.Empty, [], SolverMethod.Nonlinear, SolverOptions.Default);

        string Shown(SolverArea area) => area.Sheet is { } name
            ? workbook.FindSheet(name) is { } sheet ? references.Qualify(workbook, workbook.IndexOf(sheet), A1(area.Range), sheetIndex) : _quoting.Displayed(name, A1(area.Range))
            : A1(area.Range);

        return new SolverDraft(
            model.Objective is { } objective ? Shown(objective) : string.Empty, model.Goal, model.TargetValue,
            string.Join(';', model.Variables.Select(Shown)),
            [.. model.Constraints.Select(constraint => new SolverConstraintRow(Shown(constraint.Left), constraint.Operator, constraint.Right switch
            {
                { Area: { } area } => Shown(area),
                { Expression: { } expression } => formulas.ToDisplay("=" + expression, texts.Language.Tag),
                { Number: { } number } => number.ToString(CultureInfo.CurrentCulture),
                _ => string.Empty,
            }))],
            model.Method, model.Options)
        {
            OtherSettings = model.OtherSettings,
        };
    }

    public bool IsOperand(Workbook workbook, int sheetIndex, string text) => Operand(workbook, sheetIndex, text) is not null;

    public SolverDraftReading Read(Workbook workbook, int sheetIndex, SolverDraft draft)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(draft);
        if (draft.IsBlank) return new SolverDraftReading(null, null, texts["solver.fault.ObjectiveReference"]);

        SolverArea? objective = null;
        if (draft.Objective.Trim().Length > 0)
        {
            objective = Areas(workbook, sheetIndex, draft.Objective, ReferenceShape.Cell) is [var single] ? single : null;
            if (objective is null) return Failed(SolverFault.ObjectiveReference);
        }

        if (Areas(workbook, sheetIndex, draft.Variables, ReferenceShape.RangeList) is not { } variables) return Failed(SolverFault.VariablesReference);

        var constraints = new List<SolverModelConstraint>();
        var positions = new List<int>();
        for (var index = 0; index < draft.Constraints.Count; index++)
        {
            var row = draft.Constraints[index];
            if (row.IsBlank) continue;
            if (Areas(workbook, sheetIndex, row.Cell, ReferenceShape.Range) is not [var left]) return Failed(SolverFault.ConstraintReference, index);
            var right = row.NeedsValue ? Operand(workbook, sheetIndex, row.Value) : null;
            if (row.NeedsValue && right is null) return Failed(SolverFault.ConstraintReference, index);
            constraints.Add(new SolverModelConstraint(left, row.Operator, right));
            positions.Add(index);
        }

        var model = new SolverModel
        {
            Objective = objective,
            Goal = draft.Goal,
            TargetValue = draft.Target,
            Variables = variables,
            Constraints = constraints,
            Method = draft.Method,
            Options = draft.Options,
            OtherSettings = draft.OtherSettings,
        };
        var reading = requests.Read(workbook, sheetIndex, model);
        return reading.Request is { } request
            ? new SolverDraftReading(model, request, null)
            : Failed(reading.Fault, reading.Constraint >= 0 ? positions[reading.Constraint] : -1) with { Model = model };
    }

    private SolverDraftReading Failed(SolverFault fault, int constraint = -1) => new(null, null, constraint < 0
        ? texts[$"solver.fault.{fault}"]
        : texts.Format("solver.fault.constraint", constraint + 1, texts[$"solver.fault.{fault}"]));

    private SolverOperand? Operand(Workbook workbook, int sheetIndex, string text)
    {
        var trimmed = (text ?? string.Empty).Trim();
        if (double.TryParse(trimmed, NumberStyles.Float, CultureInfo.CurrentCulture, out var number)
            || double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out number)) return double.IsFinite(number) ? SolverOperand.Of(number) : null;
        if (Areas(workbook, sheetIndex, trimmed.TrimStart('='), ReferenceShape.Range) is [var area]) return SolverOperand.Of(area);
        if (trimmed.Length < 2 || trimmed[0] != '=') return null;
        var canonical = formulas.ToCanonical(trimmed, texts.Language.Tag);
        try
        {
            _ = new Engine.Parsing.FormulaParser().Parse(canonical);
            return new SolverOperand { Expression = canonical.TrimStart('=') };
        }
        catch (Engine.Parsing.FormulaSyntaxException)
        {
            return null;
        }
    }

    private IReadOnlyList<SolverArea>? Areas(Workbook workbook, int sheetIndex, string text, ReferenceShape shape) =>
        (reader.Read(workbook, text, sheetIndex, shape) ?? reader.Read(workbook, text.Replace(',', ';'), sheetIndex, shape)) is { } read
            ? [.. read.Select(reference => new SolverArea(reference.Range, reference.SheetIndex == sheetIndex ? null : workbook.Sheets[reference.SheetIndex].Name))]
            : null;

    private string A1(CellRange range) => range.IsSingleCell ? range.Start.ToA1() : $"{range.Start.ToA1()}:{range.End.ToA1()}";
}
