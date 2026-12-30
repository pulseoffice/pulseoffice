using System.Globalization;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.UI.Analysis;

public enum SolverReportKind { Answer, Sensitivity, Limits }

public sealed record SolverReportInput(
    Workbook Workbook, int SheetIndex, SolverModel Model, SolverRequest Request, SolverOutcome Outcome, IReadOnlyList<SolverLimit> Limits);

public interface ISolverReports
{
    IReadOnlyList<SolverReportKind> Offered(SolverRequest request, SolverOutcome outcome);

    IReadOnlyList<Worksheet> Build(IEnumerable<SolverReportKind> kinds, SolverReportInput input);
}

public sealed class SolverReports(ITextCatalog texts, ISheetRangeReferences references, ILocalFormulas formulas) : ISolverReports
{
    public IReadOnlyList<SolverReportKind> Offered(SolverRequest request, SolverOutcome outcome)
    {
        ArgumentNullException.ThrowIfNull(request);
        ArgumentNullException.ThrowIfNull(outcome);
        if (!outcome.Feasible) return [];
        var continuous = !request.HasIntegers && request.Method != SolverMethod.Evolutionary && outcome.Succeeded;
        return [SolverReportKind.Answer, .. continuous && outcome.Sensitivity is not null ? [SolverReportKind.Sensitivity] : Array.Empty<SolverReportKind>(),
            .. continuous && request.Objective is not null ? [SolverReportKind.Limits] : Array.Empty<SolverReportKind>()];
    }

    public IReadOnlyList<Worksheet> Build(IEnumerable<SolverReportKind> kinds, SolverReportInput input)
    {
        ArgumentNullException.ThrowIfNull(kinds);
        ArgumentNullException.ThrowIfNull(input);
        var taken = input.Workbook.Sheets.Select(sheet => sheet.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
        return [.. kinds.Select(kind =>
        {
            var name = Name(texts[$"solver.report.{kind}"], taken);
            taken.Add(name);
            var page = new Page(name, input.Workbook, texts.IsRightToLeft);
            page.Title(texts[$"solver.report.{kind}"]);
            page.Line(texts.FormatPlain("solver.report.sheet", input.Workbook.Sheets[input.SheetIndex].Name));
            page.Line(texts.FormatPlain("solver.report.method", texts[$"solver.method.{input.Request.Method}"]));
            page.Line(input.Outcome.Culprit is null ? texts[$"solver.status.{input.Outcome.Status}"] : string.Empty);
            switch (kind)
            {
                case SolverReportKind.Sensitivity: Sensitivity(page, input); break;
                case SolverReportKind.Limits: Limits(page, input); break;
                default: Answer(page, input); break;
            }

            return page.Finished();
        })];
    }

    private void Answer(Page page, SolverReportInput input)
    {
        var (request, outcome) = (input.Request, input.Outcome);
        page.Line(texts.FormatPlain("solver.result.effort", outcome.Iterations, outcome.Elapsed.TotalSeconds.ToString("0.0", CultureInfo.CurrentCulture)));

        if (request.Objective is { } objective)
        {
            page.Section(texts[$"solver.report.objective.{request.Goal}"]);
            page.Header([], texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.original"], texts["solver.report.final"]);
            page.Row(At(input, objective), Label(input, objective), outcome.OriginalObjective, outcome.Objective);
        }

        page.Section(texts["analysis.variableCells"]);
        page.Header([4], texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.original"], texts["solver.report.final"], texts["solver.report.type"]);
        var kinds = request.Constraints.Where(constraint => !constraint.ComparesValues)
            .GroupBy(constraint => constraint.Cell).ToDictionary(group => group.Key, group => group.Max(constraint => constraint.Operator));
        for (var index = 0; index < request.Variables.Count; index++)
        {
            var cell = request.Variables[index];
            page.Row(At(input, cell), Label(input, cell), outcome.OriginalVariables[index], outcome.Variables[index],
                texts[kinds.TryGetValue(cell, out var kind) ? $"solver.report.type.{kind}" : "solver.report.type.continuous"]);
        }

        if (request.Constraints.Count == 0) return;
        page.Section(texts["analysis.constraints"]);
        page.Header([3, 4], texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.cellValue"], texts["solver.report.formula"],
            texts["solver.report.status"], texts["solver.report.slack"]);
        for (var index = 0; index < request.Constraints.Count; index++)
        {
            var constraint = request.Constraints[index];
            var value = outcome.ConstraintValues[index];
            if (!constraint.ComparesValues)
            {
                page.Row(At(input, constraint.Cell), Label(input, constraint.Cell), value.Left,
                    $"{At(input, constraint.Cell)} = {texts[$"solver.report.type.{constraint.Operator}"]}", texts["solver.report.binding"], 0.0);
                continue;
            }

            var slack = constraint.Operator == ConstraintOperator.Equal ? 0 : Math.Abs(value.Right - value.Left);
            var binding = slack <= request.Options.Precision * 10 * (1 + Math.Abs(value.Right));
            page.Row(At(input, constraint.Cell), Label(input, constraint.Cell), value.Left, Shown(input, constraint),
                texts[binding ? "solver.report.binding" : "solver.report.notBinding"], binding ? 0.0 : slack);
        }
    }

    private void Sensitivity(Page page, SolverReportInput input)
    {
        var (request, outcome) = (input.Request, input.Outcome);
        if (outcome.Sensitivity is not { } sensitivity) return;

        page.Section(texts["analysis.variableCells"]);
        string[] header = [texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.final"],
            texts[sensitivity.Linear ? "solver.report.reducedCost" : "solver.report.reducedGradient"]];
        string[] ranges = [texts["solver.report.increase"], texts["solver.report.decrease"]];
        page.Header([], sensitivity.Linear ? [.. header, texts["solver.report.coefficient"], .. ranges] : header);
        for (var index = 0; index < request.Variables.Count; index++)
        {
            var (cell, row) = (request.Variables[index], sensitivity.Variables[index]);
            object[] shared = [At(input, cell), Label(input, cell), outcome.Variables[index], row.ReducedCost];
            page.Row(sensitivity.Linear ? [.. shared, row.ObjectiveCoefficient, Open(row.AllowableIncrease), Open(row.AllowableDecrease)] : shared);
        }

        if (sensitivity.Constraints.Count == 0) return;
        page.Section(texts["analysis.constraints"]);
        header = [texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.final"],
            texts[sensitivity.Linear ? "solver.report.shadowPrice" : "solver.report.multiplier"]];
        page.Header([], sensitivity.Linear ? [.. header, texts["solver.report.rightSide"], .. ranges] : header);
        foreach (var row in sensitivity.Constraints)
        {
            var cell = request.Constraints[row.Constraint].Cell;
            var value = outcome.ConstraintValues[row.Constraint];
            object[] shared = [At(input, cell), Label(input, cell), value.Left, row.ShadowPrice];
            page.Row(sensitivity.Linear ? [.. shared, value.Right, Open(row.AllowableIncrease), Open(row.AllowableDecrease)] : shared);
        }
    }

    private void Limits(Page page, SolverReportInput input)
    {
        var (request, outcome) = (input.Request, input.Outcome);
        if (request.Objective is { } objective)
        {
            page.Section(texts[$"solver.report.objective.{request.Goal}"]);
            page.Header([], texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.final"]);
            page.Row(At(input, objective), Label(input, objective), outcome.Objective);
        }

        page.Section(texts["analysis.variableCells"]);
        page.Header([], texts["solver.report.cell"], texts["solver.report.name"], texts["solver.report.final"],
            texts["solver.report.lower"], texts["solver.report.atLower"], texts["solver.report.upper"], texts["solver.report.atUpper"]);
        for (var index = 0; index < input.Limits.Count; index++)
        {
            var (cell, limit) = (request.Variables[index], input.Limits[index]);
            page.Row(At(input, cell), Label(input, cell), outcome.Variables[index],
                limit.Lower ?? (object)texts["solver.report.none"], limit.Lower is null ? texts["solver.report.none"] : limit.ObjectiveAtLower,
                limit.Upper ?? (object)texts["solver.report.none"], limit.Upper is null ? texts["solver.report.none"] : limit.ObjectiveAtUpper);
        }
    }

    private object Open(double range) => double.IsPositiveInfinity(range) ? texts["solver.report.none"] : range;

    private string Name(string wanted, HashSet<string> taken)
    {
        if (!taken.Contains(wanted)) return wanted;
        for (var number = 2; ; number++)
            if (!taken.Contains($"{wanted} {number}")) return $"{wanted} {number}";
    }

    private string At(SolverReportInput input, SheetCell cell) =>
        references.Qualify(input.Workbook, cell.SheetIndex, $"${CellAddress.ColumnName(cell.Address.Column)}${cell.Address.Row + 1}", input.SheetIndex);

    private string Shown(SolverReportInput input, SolverConstraint constraint)
    {
        var right = constraint.Reference is { } reference ? At(input, reference)
            : constraint.Expression is { } expression ? formulas.Shown(expression) : constraint.Value.ToString(CultureInfo.CurrentCulture);
        var symbol = constraint.Operator switch { ConstraintOperator.LessOrEqual => "≤", ConstraintOperator.GreaterOrEqual => "≥", _ => "=" };
        return $"{At(input, constraint.Cell)} {symbol} {right}";
    }

    private string Label(SolverReportInput input, SheetCell cell)
    {
        var sheet = input.Workbook.Sheets[cell.SheetIndex];
        string? Nearest(int rowStep, int columnStep)
        {
            for (var (row, column) = (cell.Address.Row - rowStep, cell.Address.Column - columnStep); row >= 0 && column >= 0; row -= rowStep, column -= columnStep)
                if (sheet.GetValue(new CellAddress(row, column)) is { Kind: ValueKind.Text } value && value.AsText().Trim() is { Length: > 0 } text) return text;
            return null;
        }

        return string.Join(' ', new[] { Nearest(0, 1), Nearest(1, 0) }.OfType<string>());
    }

    private sealed class Page(string name, Workbook workbook, bool rightToLeft)
    {
        private readonly Worksheet _sheet = new(name) { ShowGridLines = false, RightToLeft = rightToLeft };
        private readonly Dictionary<int, int> _widths = [];
        private int _row;
        private HashSet<int> _wordy = [];

        public void Title(string text)
        {
            Put(0, CellValue.Text(text), Style(CellStyle.Default with { Font = CellFont.Default with { Bold = true, Size = CellFont.Default.Size + 3 } }), measured: false);
            _row++;
        }

        public void Line(string text)
        {
            if (text.Length == 0) return;
            Put(0, CellValue.Text(text), null, measured: false);
            _row++;
        }

        public void Section(string text)
        {
            _row++;
            Put(0, CellValue.Text(text), Style(CellStyle.Default with { Font = CellFont.Default with { Bold = true } }), measured: false);
            _row++;
        }

        public void Header(int[] wordy, params string[] labels)
        {
            var line = new BorderEdge(BorderStyle.Thin, "#808080", PulseOffice.Foundation.Units.Twip.FromPoints(0.5));
            var style = CellStyle.Default with { Font = CellFont.Default with { Bold = true }, Borders = CellStyle.Default.Borders with { Bottom = line } };
            _wordy = [0, 1, .. wordy];
            for (var column = 0; column < labels.Length; column++)
                Put(column, CellValue.Text(labels[column]), Style(_wordy.Contains(column) ? style : style with { Horizontal = CellHorizontalAlignment.Right }), measured: true);
            _row++;
        }

        public void Row(params object[] cells)
        {
            for (var column = 0; column < cells.Length; column++)
                Put(column, cells[column] is double number
                    ? double.IsFinite(number) ? CellValue.Number(Math.Round(number, 10)) : CellValue.Text("–")
                    : CellValue.Text(cells[column].ToString() ?? string.Empty),
                    cells[column] is double || _wordy.Contains(column) ? null : Style(CellStyle.Default with { Horizontal = CellHorizontalAlignment.Right }), measured: true);
            _row++;
        }

        public Worksheet Finished()
        {
            foreach (var (column, characters) in _widths)
                _sheet.Layout.SetColumnWidth(column, PulseOffice.Foundation.Units.Twip.FromPoints(Math.Clamp(characters * 6.2 + 12, 56, 260)));
            return _sheet;
        }

        private int Style(CellStyle style) => workbook.Styles.Intern(style);

        private void Put(int column, CellValue value, int? style, bool measured)
        {
            var address = new CellAddress(_row, column);
            _sheet.SetValue(address, value);
            if (style is { } id) _sheet.SetStyle(address, id);
            if (measured) _widths[column] = Math.Max(_widths.GetValueOrDefault(column), value.ToString().Length);
        }
    }
}
