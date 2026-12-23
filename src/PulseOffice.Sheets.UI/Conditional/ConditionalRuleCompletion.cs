using System.Globalization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.UI.Conditional;

public interface IConditionalRuleCompletion
{
    ConditionalRule? Complete(ConditionalRuleDraft draft, IReadOnlyList<CellRange> ranges, string language);

    ConditionalRule Compared(ConditionalRule rule, IReadOnlyList<string> operands, string language);

    string Operand(string typed);

    string Shown(string operand);
}

public sealed class ConditionalRuleCompletion(IConditionalRuleCatalog catalog, IFormulaLocalization formulas, ISpreadsheetLocale? locale = null) : IConditionalRuleCompletion
{
    private readonly ISpreadsheetLocale _locale = locale ?? new SystemSpreadsheetLocale();

    private readonly PulseOffice.Sheets.Engine.Operations.ConditionalComparisonFormula _comparison = new();

    public ConditionalRule Compared(ConditionalRule rule, IReadOnlyList<string> operands, string language)
    {
        ArgumentNullException.ThrowIfNull(rule);
        ArgumentNullException.ThrowIfNull(operands);
        if (!operands.Any(IsExpression)) return rule with { Formula = null, Operands = operands };
        var expressions = operands.Select(operand => IsExpression(operand)
            ? formulas.ToCanonical(operand.Trim(), language).TrimStart('=')
            : double.TryParse(operand, NumberStyles.Float, CultureInfo.InvariantCulture, out _) ? operand : Quoted(operand)).ToList();
        return rule with { Formula = "=" + _comparison.Expression(rule.Operator, rule.Anchor, expressions), Operands = [] };
    }

    private bool IsExpression(string operand) => operand.TrimStart().StartsWith('=') && operand.Trim().Length > 1;

    private string Quoted(string text) => "\"" + text.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"";

    public ConditionalRule? Complete(ConditionalRuleDraft draft, IReadOnlyList<CellRange> ranges, string language)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(ranges);
        if (ranges.Count == 0) return null;

        var rule = draft.Rule with
        {
            Range = ranges[0],
            AdditionalRanges = [.. ranges.Skip(1)],
            Thresholds = [.. draft.Rule.Thresholds.Select(threshold => Canonical(threshold, language))],
        };
        var kind = catalog.KindOf(rule);

        if (kind == ConditionalRuleKind.Formula)
        {
            var typed = draft.TypedFormula.Trim();
            if (typed.Length == 0) return null;
            return rule with { Formula = formulas.ToCanonical(typed.StartsWith('=') ? typed : "=" + typed, language), Operands = [] };
        }

        if (!catalog.IsStyled(kind)) return rule with { Formula = null };

        if (kind is ConditionalRuleKind.Date or ConditionalRuleKind.Average or ConditionalRuleKind.Duplicates or ConditionalRuleKind.Blanks)
            return rule with { Formula = null, Operands = [] };

        var needed = kind == ConditionalRuleKind.CellValue && rule.Operator is ConditionOperator.Between or ConditionOperator.NotBetween ? 2 : 1;
        var operands = draft.TypedOperands.Take(needed).Select(typed => kind == ConditionalRuleKind.Text ? typed : Operand(typed)).ToList();
        if (operands.Count < needed || operands.Any(operand => operand.Length == 0)) return null;
        if (kind == ConditionalRuleKind.TopBottom)
        {
            var percent = rule.Operator is ConditionOperator.TopPercent or ConditionOperator.BottomPercent;
            if (!double.TryParse(operands[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var count) || !double.IsFinite(count) || count < 1 || (percent && count > 100)) return null;
            operands = [Math.Round(count).ToString(CultureInfo.InvariantCulture)];
        }
        return kind == ConditionalRuleKind.CellValue ? Compared(rule, operands, language) : rule with { Formula = null, Operands = operands };
    }

    private ConditionalThreshold Canonical(ConditionalThreshold threshold, string language)
    {
        if (threshold is not { Kind: ConditionalThresholdKind.Formula, Formula: { Length: > 0 } typed }) return threshold;
        var marked = typed.TrimStart().StartsWith('=');
        var canonical = formulas.ToCanonical(marked ? typed.Trim() : "=" + typed.Trim(), language);
        return threshold with { Formula = marked ? canonical : canonical.TrimStart('=') };
    }

    public string Operand(string typed)
    {
        ArgumentNullException.ThrowIfNull(typed);
        var text = typed.Trim();
        if (text.StartsWith('=')) return text;
        return double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, _locale.Culture, out var number)
            ? number.ToString(CultureInfo.InvariantCulture)
            : text;
    }

    public string Shown(string operand) =>
        double.TryParse(operand, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) ? number.ToString(_locale.Culture) : operand;
}
