using PulseOffice.Document.Commands;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.UI.Conditional;

public interface IConditionalRuleStore
{
    Worksheet? Sheet { get; }

    IReadOnlyList<ConditionalRule> Rules();

    bool Replace(IReadOnlyList<ConditionalRule> after, string title);
}

public sealed class ConditionalRuleStore(IActiveSheetContext context, ISheetFormatGate gate) : IConditionalRuleStore
{
    public Worksheet? Sheet =>
        context.Workbook is { } workbook && context.SheetIndex >= 0 && context.SheetIndex < workbook.Sheets.Count
            ? workbook.Sheets[context.SheetIndex]
            : null;

    public IReadOnlyList<ConditionalRule> Rules() => Sheet is { } sheet ? [.. sheet.ConditionalRules.OrderBy(rule => rule.Priority)] : [];

    public bool Replace(IReadOnlyList<ConditionalRule> after, string title)
    {
        ArgumentNullException.ThrowIfNull(after);
        if (Sheet is not { } sheet || gate.Refuses(sheet)) return false;
        var before = sheet.ConditionalRules.ToList();
        var ordered = after.Select((rule, index) => rule.Priority == index ? rule : rule with { Priority = index }).ToList();
        if (ordered.SequenceEqual(before)) return false;

        void Set(IReadOnlyList<ConditionalRule> rules)
        {
            sheet.ConditionalRules.Clear();
            sheet.ConditionalRules.AddRange(rules);
            context.RequestRefresh();
        }

        Set(ordered);
        context.History?.Push(new DelegateAction(title, redo: () => Set(ordered), undo: () => Set(before)));
        return true;
    }
}
