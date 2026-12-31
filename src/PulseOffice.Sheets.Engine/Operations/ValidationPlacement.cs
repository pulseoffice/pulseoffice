using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

public interface IValidationPlacement
{
    IReadOnlyList<DataValidation> Place(IReadOnlyList<DataValidation> existing, CellRange area, DataValidation? rule);
}

public sealed class ValidationPlacement : IValidationPlacement
{
    private readonly RangeAreas _cutter = new();

    public IReadOnlyList<DataValidation> Place(IReadOnlyList<DataValidation> existing, CellRange area, DataValidation? rule)
    {
        ArgumentNullException.ThrowIfNull(existing);

        var placed = new List<DataValidation>();
        foreach (var validation in existing)
        {
            if (!validation.Range.IntersectsWith(area))
            {
                placed.Add(validation);
                continue;
            }
            placed.AddRange(_cutter.Without([validation.Range], area).Select(piece => Reanchored(validation, piece)));
        }
        if (rule is not null) placed.Add(rule);
        return placed;
    }

    private DataValidation Reanchored(DataValidation validation, CellRange range) =>
        _anchoring.Reanchored(validation, range.Start, range);

    private readonly ValidationAnchoring _anchoring = new();
}

public interface IValidationAnchoring
{
    DataValidation Reanchored(DataValidation validation, CellAddress start, CellRange range);
}

public sealed class ValidationAnchoring : IValidationAnchoring
{
    private readonly FormulaTranslator _translator = new();

    public DataValidation Reanchored(DataValidation validation, CellAddress start, CellRange range)
    {
        ArgumentNullException.ThrowIfNull(validation);

        return start == validation.Range.Start
            ? validation with { Range = range }
            : validation with
            {
                Range = range,
                FirstFormula = Shifted(validation.FirstFormula, validation.Range.Start, start),
                SecondFormula = Shifted(validation.SecondFormula, validation.Range.Start, start),
            };
    }

    private string? Shifted(string? formula, CellAddress from, CellAddress to)
    {
        if (string.IsNullOrEmpty(formula)) return formula;

        var prefixed = formula.StartsWith('=');
        var moved = _translator.Translate(prefixed ? formula : "=" + formula, to.Row - from.Row, to.Column - from.Column);
        return moved is null ? formula : prefixed ? moved : moved.TrimStart('=');
    }
}
