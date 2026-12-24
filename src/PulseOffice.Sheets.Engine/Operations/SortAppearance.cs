using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;

namespace PulseOffice.Sheets.Engine.Operations;

public interface ISortAppearance
{
    bool Matches(Worksheet sheet, CellAddress address, SortMark mark);

    IReadOnlyList<SortMark> MarksIn(Worksheet sheet, CellRange cells, SortBasis basis);
}

public sealed class SortAppearance(ConditionalFormattingEvaluator? conditional) : ISortAppearance
{
    public bool Matches(Worksheet sheet, CellAddress address, SortMark mark)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(mark);
        return Equals(MarkOf(sheet, address, mark.Basis), mark);
    }

    public IReadOnlyList<SortMark> MarksIn(Worksheet sheet, CellRange cells, SortBasis basis)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var marks = new List<SortMark>();
        if (basis == SortBasis.Values) return marks;
        foreach (var address in cells.Cells())
            if (MarkOf(sheet, address, basis) is { } mark && !marks.Contains(mark) && (basis != SortBasis.Icon || mark.Icon is not null))
                marks.Add(mark);
        return marks;
    }

    private SortMark MarkOf(Worksheet sheet, CellAddress address, SortBasis basis)
    {
        var styles = sheet.Owner?.Styles;
        var plain = styles?.Get(sheet.StyleIdAt(address)) ?? Styling.CellStyle.Default;
        var appearance = conditional is not null && sheet.ConditionalRules.Count > 0 ? conditional.Evaluate(sheet, address) : ConditionalAppearance.None;
        var shown = appearance.Over(plain);
        return basis switch
        {
            SortBasis.CellColor => new SortMark(basis, Hex(appearance.ScaleColorHex ?? shown.BackgroundHex)),
            SortBasis.FontColor => new SortMark(basis, Hex(shown.Font.ColorHex)),
            SortBasis.Icon => new SortMark(basis, Icon: appearance.IconSetName is { } set && appearance.IconIndex is { } index ? new ConditionalIconChoice(set, index) : null),
            _ => new SortMark(basis),
        };
    }

    private string? Hex(string? color) => color?.ToUpperInvariant();
}
