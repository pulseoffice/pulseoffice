using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Engine.Operations;

internal sealed class RangeMoveSplitter(RangeMoveEdit edit)
{
    private readonly RangeAreas _cutter = new();

    public void SplitRules(Worksheet sheet)
    {
        var rules = sheet.ConditionalRules;
        for (var index = rules.Count - 1; index >= 0; index--)
        {
            var rule = rules[index];
            var inside = rule.Ranges.Select(range => _cutter.Inside(range, edit.Move.Source)).OfType<CellRange>().ToList();
            var outside = _cutter.Without([.. rule.Ranges], edit.Move.Source);
            if (inside.Count == 0 || outside.Count == 0) continue;

            rules[index] = Reanchored(rule, outside);
            rules.Insert(index + 1, Reanchored(rule, inside));
        }
    }

    public void SplitValidations(Worksheet sheet)
    {
        var validations = sheet.Validations;
        for (var index = validations.Count - 1; index >= 0; index--)
        {
            var validation = validations[index];
            if (_cutter.Inside(validation.Range, edit.Move.Source) is not { } core || core == validation.Range) continue;

            validations.RemoveAt(index);
            validations.InsertRange(index, [.. _cutter.Without([validation.Range], edit.Move.Source).Append(core)
                .Select(piece => Reanchored(validation, piece))]);
        }
    }

    private ConditionalRule Reanchored(ConditionalRule rule, IReadOnlyList<CellRange> ranges)
    {
        return rule.WithFormulas(formula => Shifted(formula, rule.Range.Start, ranges[0].Start)) with
        {
            Range = ranges[0],
            AdditionalRanges = [.. ranges.Skip(1)],
        };
    }

    private DataValidation Reanchored(DataValidation validation, CellRange range)
    {
        return validation with
        {
            Range = range,
            FirstFormula = Shifted(validation.FirstFormula, validation.Range.Start, range.Start),
            SecondFormula = Shifted(validation.SecondFormula, validation.Range.Start, range.Start),
        };
    }

    private string? Shifted(string? formula, CellAddress from, CellAddress to) =>
        from == to ? formula : edit.Rewrite(new OffsetRewriter(to.Row - from.Row, to.Column - from.Column), formula);
}
