using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Parsing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed record ValidationOutcome(bool IsValid, DataValidation? Rule)
{
    public static readonly ValidationOutcome Valid = new(true, null);

    public bool Blocks => Reported && Rule?.Alert == ValidationAlert.Stop;

    public bool Reported => !IsValid && Rule?.ShowErrorAlert != false;
}

public interface IDataValidator
{
    DataValidation? RuleAt(Worksheet sheet, CellAddress address);

    ValidationOutcome Validate(CalculationEngine engine, int sheetIndex, CellAddress address, CellValue value);

    IReadOnlyList<string> ChoicesOf(CalculationEngine engine, int sheetIndex, DataValidation rule);
}

public sealed class DataValidator(IValidationChoiceOrder order) : IDataValidator
{
    private readonly FormulaTranslator _translator = new();

    public DataValidator()
        : this(new ValidationChoiceOrder())
    {
    }

    public DataValidation? RuleAt(Worksheet sheet, CellAddress address)
    {
        ArgumentNullException.ThrowIfNull(sheet);

        return sheet.Validations.LastOrDefault(rule => rule.Range.Contains(address));
    }

    public ValidationOutcome Validate(
        CalculationEngine engine, int sheetIndex, CellAddress address, CellValue value)
    {
        ArgumentNullException.ThrowIfNull(engine);

        var sheet = engine.Workbook.Sheets[sheetIndex];
        var rule = RuleAt(sheet, address);

        if (rule is null || rule.Kind == ValidationKind.Any) return ValidationOutcome.Valid;
        if (value.IsEmpty) return rule.AllowBlank ? ValidationOutcome.Valid : new ValidationOutcome(false, rule);

        var candidate = new Candidate(new SheetCell(sheetIndex, address), value);
        var valid = rule.Kind switch
        {
            ValidationKind.List => ChoicesOf(engine, sheetIndex, rule)
                .Contains(Describe(value), StringComparer.CurrentCultureIgnoreCase),

            ValidationKind.TextLength => Compare(engine, candidate, rule, Describe(value).Length),

            ValidationKind.WholeNumber => value.TryCoerceToNumber(out var whole)
                && Math.Abs(whole - Math.Round(whole)) < 1e-9
                && Compare(engine, candidate, rule, whole),

            ValidationKind.Decimal or ValidationKind.Date or ValidationKind.Time =>
                value.TryCoerceToNumber(out var number) && Compare(engine, candidate, rule, number),

            ValidationKind.Custom => IsTrue(engine, candidate, rule, rule.FirstFormula),

            _ => true,
        };

        return valid ? ValidationOutcome.Valid : new ValidationOutcome(false, rule);
    }

    public IReadOnlyList<string> ChoicesOf(CalculationEngine engine, int sheetIndex, DataValidation rule)
    {
        ArgumentNullException.ThrowIfNull(engine);
        ArgumentNullException.ThrowIfNull(rule);

        if (rule.ListValues.Count > 0) return order.Arrange(rule.ListValues, rule.SortDropdown);
        if (string.IsNullOrWhiteSpace(rule.FirstFormula)) return [];

        var values = Evaluate(engine, new SheetCell(sheetIndex, rule.Range.Start), null, rule, rule.FirstFormula);

        return order.Arrange([.. values.Where(value => !value.IsEmpty).Select(Describe)], rule.SortDropdown);
    }

    private bool Compare(
        CalculationEngine engine, Candidate candidate, DataValidation rule, double value)
    {
        var first = Number(engine, candidate, rule, rule.FirstFormula);
        var second = Number(engine, candidate, rule, rule.SecondFormula);

        if (first is null) return true;

        return rule.Operator switch
        {
            ValidationOperator.Between => second is not null && value >= first && value <= second,
            ValidationOperator.NotBetween => second is not null && (value < first || value > second),
            ValidationOperator.Equal => Math.Abs(value - first.Value) < 1e-9,
            ValidationOperator.NotEqual => Math.Abs(value - first.Value) >= 1e-9,
            ValidationOperator.Greater => value > first,
            ValidationOperator.Less => value < first,
            ValidationOperator.GreaterOrEqual => value >= first,
            _ => value <= first,
        };
    }

    private double? Number(
        CalculationEngine engine, Candidate candidate, DataValidation rule, string? formula)
    {
        if (string.IsNullOrWhiteSpace(formula)) return null;

        if (double.TryParse(formula, System.Globalization.NumberStyles.Any,
            System.Globalization.CultureInfo.InvariantCulture, out var literal)) return literal;

        var values = Evaluate(engine, candidate.Cell, candidate, rule, formula);

        return values.FirstOrDefault().TryCoerceToNumber(out var number) ? number : null;
    }

    private bool IsTrue(
        CalculationEngine engine, Candidate candidate, DataValidation rule, string? formula)
    {
        if (string.IsNullOrWhiteSpace(formula)) return true;

        var values = Evaluate(engine, candidate.Cell, candidate, rule, formula);
        var first = values.FirstOrDefault();

        return first.Kind switch
        {
            ValueKind.Boolean => first.AsBoolean(),
            ValueKind.Number => Math.Abs(first.AsNumber()) > 1e-12,
            ValueKind.Error => false,
            _ => false,
        };
    }

    private IReadOnlyList<CellValue> Evaluate(
        CalculationEngine engine, SheetCell origin, Candidate? candidate, DataValidation rule, string formula)
    {
        var address = origin.Address;
        var written = formula.StartsWith('=') ? formula : "=" + formula;
        var translated = _translator.Translate(
            written, address.Row - rule.Range.Start.Row, address.Column - rule.Range.Start.Column);

        if (translated is null) return [];

        try
        {
            return engine.EvaluateExpression(translated, origin, candidate is { } placed
                ? new Dictionary<SheetCell, CellValue> { [placed.Cell] = placed.Value }
                : null);
        }
        catch (FormulaSyntaxException)
        {
            return [];
        }
    }

    private sealed record Candidate(SheetCell Cell, CellValue Value);

    private string Describe(CellValue value) =>
        value.Kind == ValueKind.Text ? value.AsText() : value.ToString();
}
