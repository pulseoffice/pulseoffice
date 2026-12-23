using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

internal sealed class BareFormulaRewrite
{
    public string? Rewrite(StructureRewriter rewriter, string? formula)
    {
        if (string.IsNullOrEmpty(formula)) return formula;

        var prefixed = formula.StartsWith('=');
        var rewritten = rewriter.Rewrite(prefixed ? formula : "=" + formula);

        return rewritten is null ? formula : prefixed ? rewritten : rewritten.TrimStart('=');
    }
}

internal sealed class BreaksPart : StructurePart
{
    public override bool WholeLinesOnly => true;

    public override void Apply(StructureEdit edit)
    {
        var breaks = edit.Shift.Rows ? edit.Sheet.RowBreaks : edit.Sheet.ColumnBreaks;
        var moved = breaks.Select(position => edit.Shift.Move(position)).OfType<int>().Where(position => position > 0).ToList();

        breaks.Clear();
        breaks.UnionWith(moved);
    }
}

internal sealed class LeadingBand
{
    public int Adjusted(StructureEdit edit, int count)
    {
        var change = edit.Change;
        if (change.Index >= count) return count;

        var limit = edit.Shift.Rows ? CellAddress.MaxRows - 1 : CellAddress.MaxColumns - 1;
        return change.IsInsertion
            ? Math.Min(count + change.Count, limit)
            : count - (Math.Min(count, change.Index + change.Count) - change.Index);
    }
}

internal sealed class FrozenPanesPart : StructurePart
{
    private readonly LeadingBand _band = new();

    public override bool WholeLinesOnly => true;

    public override void Apply(StructureEdit edit)
    {
        var frozen = edit.Sheet.Frozen;
        edit.Sheet.Frozen = edit.Shift.Rows
            ? frozen with { Rows = _band.Adjusted(edit, frozen.Rows) }
            : frozen with { Columns = _band.Adjusted(edit, frozen.Columns) };
    }
}

internal sealed class TitleBandShift
{
    public PrintTitleBand Adjusted(StructureEdit edit, PrintTitleBand band)
    {
        if (band.IsEmpty) return band;

        var change = edit.Change;
        var limit = edit.Shift.Rows ? CellAddress.MaxRows : CellAddress.MaxColumns;

        if (change.IsInsertion)
        {
            if (change.Index > band.End) return band;
            if (change.Index < band.Start)
            {
                var start = Math.Min(band.Start + change.Count, limit - 1);
                return new PrintTitleBand(start, Math.Min(band.Count, limit - start));
            }
            return new PrintTitleBand(band.Start, Math.Min(band.Count + change.Count, limit - band.Start));
        }

        var last = change.Index + change.Count - 1;
        if (change.Index > band.End) return band;

        var removedBefore = Math.Max(0, Math.Min(last, band.Start - 1) - change.Index + 1);
        var removedInside = Math.Max(0, Math.Min(last, band.End) - Math.Max(change.Index, band.Start) + 1);
        return new PrintTitleBand(band.Start - removedBefore, band.Count - removedInside);
    }
}

internal sealed class PrintTitlesPart : StructurePart
{
    private readonly TitleBandShift _band = new();

    public override bool WholeLinesOnly => true;

    public override void Apply(StructureEdit edit)
    {
        var sheet = edit.Sheet;
        if (edit.Shift.Rows) sheet.PrintTitleRows = _band.Adjusted(edit, sheet.PrintTitleRows);
        else sheet.PrintTitleColumns = _band.Adjusted(edit, sheet.PrintTitleColumns);
    }
}

internal sealed class NamesPart : StructurePart
{
    private readonly BareFormulaRewrite _bare = new();

    public override void Apply(StructureEdit edit)
    {
        var workbook = edit.Engine.Workbook;

        foreach (var name in workbook.DefinedNames.ToList())
        {
            var rewriter = new StructureRewriter(edit.Change, name.Scope ?? string.Empty);
            if (_bare.Rewrite(rewriter, name.Expression) is { } expression && expression != name.Expression)
                workbook.DefineName(name with { Expression = expression });
        }
    }
}

internal sealed class ConditionsElsewherePart : StructurePart
{
    private readonly BareFormulaRewrite _bare = new();

    public override void Apply(StructureEdit edit)
    {
        foreach (var sheet in edit.Engine.Workbook.Sheets.Where(sheet => !ReferenceEquals(sheet, edit.Sheet)))
        {
            var rewriter = new StructureRewriter(edit.Change, sheet.Name);

            for (var index = 0; index < sheet.ConditionalRules.Count; index++)
            {
                var rule = sheet.ConditionalRules[index];
                var rewritten = rule.WithFormulas(text => _bare.Rewrite(rewriter, text));
                if (!rewritten.SameFormulas(rule)) sheet.ConditionalRules[index] = rewritten;
            }

            for (var index = 0; index < sheet.Validations.Count; index++)
            {
                var validation = sheet.Validations[index];
                var first = _bare.Rewrite(rewriter, validation.FirstFormula);
                var second = _bare.Rewrite(rewriter, validation.SecondFormula);
                if (first != validation.FirstFormula || second != validation.SecondFormula)
                    sheet.Validations[index] = validation with { FirstFormula = first, SecondFormula = second };
            }
        }
    }
}

internal sealed class QueryBindingsPart : StructurePart
{
    public override IEnumerable<CellRange> Blocks(Workbook workbook, int sheetIndex, Worksheet sheet) =>
        sheet.QueryBindings.All.Select(binding => binding.Range);

    public override void Apply(StructureEdit edit)
    {
        var bindings = edit.Sheet.QueryBindings;

        foreach (var binding in bindings.All.ToList())
        {
            if (edit.Shift.Move(binding.Range) is { } range && edit.Shift.Move(binding.Anchor) is { } anchor)
                bindings.AddOrUpdate(binding with { Range = range, Anchor = anchor });
            else
                bindings.Remove(binding.Id);
        }
    }
}

internal sealed class PivotsPart : StructurePart
{
    public override void Apply(StructureEdit edit)
    {
        var pivots = edit.Engine.Workbook.Pivots;

        for (var index = 0; index < pivots.Count; index++)
        {
            var pivot = pivots[index];
            var moved = pivot;

            if (!pivot.IsExternal && pivot.SourceQueryBindingId is null && Same(pivot.SourceSheet, edit) && edit.Shift.Move(pivot.SourceRange) is { } source)
                moved = moved with { SourceRange = source, Fields = Fields(edit, pivot, source) };

            if (Same(pivot.DestinationSheet, edit) && edit.Shift.Move(pivot.Destination) is { } destination)
                moved = moved with { Destination = destination };

            if (Same(pivot.DestinationSheet, edit) && pivot.OutputRange is { } output)
                moved = moved with { OutputRange = edit.Shift.Move(output) };

            if (moved != pivot) pivots[index] = moved;
        }
    }

    private bool Same(string sheet, StructureEdit edit) =>
        string.Equals(sheet, edit.Change.SheetName, StringComparison.OrdinalIgnoreCase);

    private IReadOnlyList<Pivot.PivotField> Fields(StructureEdit edit, Pivot.PivotDefinition pivot, CellRange source)
    {
        if (edit.Shift.Rows || !edit.Change.InBand(pivot.SourceRange.Start) || !edit.Change.InBand(pivot.SourceRange.End)) return pivot.Fields;

        return [.. pivot.Fields
            .Select(field => field.IsCalculated ? field
                : edit.Shift.Move(pivot.SourceRange.Start.Column + field.SourceColumnIndex) is { } column
                    ? field with { SourceColumnIndex = column - source.Start.Column }
                    : null)
            .OfType<Pivot.PivotField>()];
    }
}

internal sealed class SparklinesPart : StructurePart
{
    public override void Apply(StructureEdit edit)
    {
        foreach (var owner in edit.Engine.Workbook.Sheets)
        {
            var host = ReferenceEquals(owner, edit.Sheet);
            var groups = owner.Sparklines.Groups;
            var moved = groups.Select(group => Moved(edit, owner, group, host)).OfType<SparklineGroup>().ToList();
            if (moved.Count == groups.Count && moved.Zip(groups).All(pair => ReferenceEquals(pair.First, pair.Second))) continue;

            owner.Sparklines.Clear();
            owner.Sparklines.AddRange(moved);
        }
    }

    private static SparklineGroup? Moved(StructureEdit edit, Worksheet owner, SparklineGroup group, bool host)
    {
        var lines = group.Sparklines
            .Select(sparkline => Moved(edit, owner, sparkline, host))
            .OfType<Sparkline>()
            .ToList();
        if (lines.Count == 0) return null;

        var dates = group.DateRange is { } range && OnEditedSheet(edit, owner, group.DateSheet)
            ? edit.Shift.Move(range)
            : group.DateRange;

        return lines.SequenceEqual(group.Sparklines) && dates == group.DateRange
            ? group
            : group with { Sparklines = lines, DateRange = dates, DateSheet = dates is null ? null : group.DateSheet };
    }

    private static Sparkline? Moved(StructureEdit edit, Worksheet owner, Sparkline sparkline, bool host)
    {
        var cell = host ? edit.Shift.Move(sparkline.Cell) : sparkline.Cell;
        if (cell is not { } placed) return null;

        if (sparkline.Broken) return placed == sparkline.Cell ? sparkline : sparkline with { Cell = placed };
        var source = OnEditedSheet(edit, owner, sparkline.SourceSheet) ? edit.Shift.Move(sparkline.Source) : sparkline.Source;
        if (source is not { } kept) return sparkline with { Cell = placed, Broken = true };

        return placed == sparkline.Cell && kept == sparkline.Source ? sparkline : sparkline with { Cell = placed, Source = kept };
    }

    private static bool OnEditedSheet(StructureEdit edit, Worksheet owner, string? sheet) =>
        string.Equals(sheet ?? owner.Name, edit.Change.SheetName, StringComparison.OrdinalIgnoreCase);
}

internal sealed class ScenariosPart : StructurePart
{
    public override IEnumerable<CellRange> Blocks(Workbook workbook, int sheetIndex, Worksheet sheet) =>
        sheet.Scenarios.SelectMany(scenario => scenario.Areas);

    public override void Apply(StructureEdit edit)
    {
        var scenarios = edit.Sheet.Scenarios;
        var rewriter = new StructureRewriter(edit.Change, edit.Sheet.Name);

        for (var index = scenarios.Count - 1; index >= 0; index--)
        {
            var scenario = scenarios[index];

            List<CellRange> areas = [.. scenario.Areas.Select(edit.Shift.Move).OfType<CellRange>()];
            if (areas.Count == 0)
            {
                scenarios.RemoveAt(index);
                continue;
            }

            scenarios[index] = scenario with
            {
                Range = CellRange.Enclosing(areas),
                Areas = areas,
                Values = Moved(edit, scenario.Values, value => value),
                Formulas = Moved(edit, scenario.Formulas, formula => rewriter.Rewrite(formula) ?? formula),
            };
        }
    }

    private Dictionary<CellAddress, T> Moved<T>(StructureEdit edit, IReadOnlyDictionary<CellAddress, T> cells, Func<T, T> rewrite)
    {
        var moved = new Dictionary<CellAddress, T>();
        foreach (var (address, content) in cells)
            if (edit.Shift.Move(address) is { } target) moved[target] = rewrite(content);
        return moved;
    }
}

internal sealed class SolverPart : StructurePart
{
    private readonly BareFormulaRewrite _bare = new();

    public override void Apply(StructureEdit edit)
    {
        foreach (var owner in edit.Engine.Workbook.Sheets)
        {
            if (owner.Solver is not { } model) continue;
            var rewriter = new StructureRewriter(edit.Change, owner.Name);
            owner.Solver = model.Rewritten(
                area => string.Equals(area.Sheet ?? owner.Name, edit.Change.SheetName, StringComparison.OrdinalIgnoreCase)
                    ? edit.Shift.Move(area.Range) is { } moved ? area with { Range = moved } : null
                    : area,
                expression => _bare.Rewrite(rewriter, expression) ?? expression);
        }
    }
}

internal sealed class LabelsPart : StructurePart
{
    public override void Apply(StructureEdit edit)
    {
        var labels = edit.Sheet.Labels;
        var moved = labels.All
            .Select(label => edit.Shift.Move(label.Labels) is { } names && edit.Shift.Move(label.Data) is { } data
                ? label with { Labels = names, Data = data }
                : null)
            .OfType<LabelRange>()
            .ToList();

        labels.Clear();
        foreach (var label in moved) labels.Add(label);
    }
}
