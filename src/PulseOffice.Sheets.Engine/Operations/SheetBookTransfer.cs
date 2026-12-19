using PulseOffice.Sheets;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public interface ISheetBookTransfer
{
    Worksheet Copy(Workbook source, Worksheet sheet, Workbook target, string name, int position, string? sourcePath = null);
}

public sealed class SheetBookTransfer(ISheetDuplicator duplicator, IStyleTransplant styles, ICalendarFormats calendars) : ISheetBookTransfer
{
    public SheetBookTransfer() : this(new SheetDuplicator(), new StyleTransplant(), new CalendarFormats())
    {
    }

    public Worksheet Copy(Workbook source, Worksheet sheet, Workbook target, string name, int position, string? sourcePath = null)
    {
        ArgumentNullException.ThrowIfNull(source);
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(target);

        var duplicate = duplicator.Duplicate(source, sheet, name);
        var copy = duplicate.Sheet;
        var carried = new Dictionary<int, int>();
        int Carried(int styleId)
        {
            if (!carried.TryGetValue(styleId, out var id))
            {
                id = target.Styles.Intern(styles.Carry(source.Styles.Get(styleId), source.NumberFormats, target.NumberFormats));
                carried[styleId] = id;
            }
            return id;
        }

        var links = Links(source, sheet, target, sourcePath);
        string? Linked(string? formula) =>
            formula is null || links.Count == 0 ? formula : Unprefixed(links.Aggregate(Prefixed(formula), (text, link) => link.Rewrite(text) ?? text), formula);

        var shift = source.Calculation.DateEpoch.DayNumber - target.Calculation.DateEpoch.DayNumber;
        foreach (var (address, cell) in copy.NonEmptyCells().ToList())
        {
            var value = shift != 0 && cell.Formula is null && cell.Value.Kind == ValueKind.Number && cell.Value.AsNumber() >= 1
                && cell.HasStyle && calendars.NamesDays(source, cell.StyleId)
                ? CellValue.Number(cell.Value.AsNumber() + shift)
                : cell.Value;
            copy[address] = cell with
            {
                Value = value,
                Formula = Linked(cell.Formula),
                StyleId = cell.HasStyle ? Carried(cell.StyleId) : cell.StyleId,
            };
        }

        foreach (var run in copy.Layout.ColumnStyles.Runs.ToList()) copy.Layout.SetColumnStyles(run.First, run.Last, Carried(run.Value));
        foreach (var run in copy.Layout.RowStyles.Runs.ToList()) copy.Layout.SetRowStyles(run.First, run.Last, Carried(run.Value));
        foreach (var block in copy.Layout.StyleBlocks.All.ToList())
            copy.Layout.SetStyleBlock(new Addressing.CellRange(new Addressing.CellAddress(block.FirstRow, block.FirstColumn), new Addressing.CellAddress(block.LastRow, block.LastColumn)), Carried(block.StyleId));

        var rules = copy.ConditionalRules.Select(rule => rule.WithFormulas(Linked) with
        {
            Style = styles.Carry(rule.Style, source.NumberFormats, target.NumberFormats),
        }).ToList();
        copy.ConditionalRules.Clear();
        copy.ConditionalRules.AddRange(rules);

        var validations = copy.Validations.Select(validation => validation with
        {
            FirstFormula = Linked(validation.FirstFormula),
            SecondFormula = Linked(validation.SecondFormula),
        }).ToList();
        copy.Validations.Clear();
        copy.Validations.AddRange(validations);

        var names = duplicate.Names
            .Where(defined => target.DefinedNames.All(existing => !string.Equals(existing.Name, defined.Name, StringComparison.OrdinalIgnoreCase) || !string.Equals(existing.Scope, name, StringComparison.OrdinalIgnoreCase)))
            .Select(defined => defined with { Expression = Linked(defined.Expression)! })
            .ToList();
        var pivots = duplicate.Pivots.Where(pivot => string.Equals(pivot.SourceSheet, name, StringComparison.OrdinalIgnoreCase)).ToList();

        duplicator.Insert(target, duplicate with { Names = names, Pivots = pivots, Tables = [] }, position);
        return copy;
    }

    private static string Prefixed(string expression) => expression.StartsWith('=') ? expression : "=" + expression;

    private static string Unprefixed(string rewritten, string original) => original.StartsWith('=') ? rewritten : rewritten[1..];

    private List<SheetNameRewriter> Links(Workbook source, Worksheet moved, Workbook target, string? sourcePath)
    {
        if (sourcePath is null) return [];
        var uri = new Uri(sourcePath).AbsoluteUri;
        return [.. source.Sheets
            .Where(other => !ReferenceEquals(other, moved) && target.FindSheet(other.Name) is null)
            .Select(other => new SheetNameRewriter(other.Name, $"'{uri}'#${other.Name}"))];
    }
}
