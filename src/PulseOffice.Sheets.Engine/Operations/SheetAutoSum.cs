using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Engine.Operations;

public readonly record struct AutoSumPlacement(CellAddress Target, CellRange Source)
{
    public string Formula => $"=SUM({Source})";
}

public interface ISheetAutoSum
{
    IReadOnlyList<AutoSumPlacement> Plan(Worksheet sheet, CellRange selection);
}

public sealed class SheetAutoSum : ISheetAutoSum
{
    public IReadOnlyList<AutoSumPlacement> Plan(Worksheet sheet, CellRange selection)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return selection.IsSingleCell ? Around(sheet, selection.Start) : Below(sheet, selection);
    }

    private static IReadOnlyList<AutoSumPlacement> Around(Worksheet sheet, CellAddress target)
    {
        var above = Run(sheet, target, -1, 0);
        if (above is { } up) return [new AutoSumPlacement(target, up)];
        return Run(sheet, target, 0, -1) is { } left ? [new AutoSumPlacement(target, left)] : [];
    }

    private static IReadOnlyList<AutoSumPlacement> Below(Worksheet sheet, CellRange selection)
    {
        var lastRowEmpty = selection.RowCount > 1 && IsEmpty(sheet, Row(selection, selection.End.Row));
        var lastColumnEmpty = selection.ColumnCount > 1 && IsEmpty(sheet, Column(selection, selection.End.Column));
        if (lastRowEmpty || lastColumnEmpty)
        {
            var body = new CellRange(selection.Start, new CellAddress(
                lastRowEmpty ? selection.End.Row - 1 : selection.End.Row,
                lastColumnEmpty ? selection.End.Column - 1 : selection.End.Column));
            var placements = new List<AutoSumPlacement>();
            if (lastRowEmpty)
                placements.AddRange(Totals(sheet, body, vertical: true, selection.End.Row));
            if (lastColumnEmpty)
                placements.AddRange(Totals(sheet, body, vertical: false, selection.End.Column));
            if (lastRowEmpty && lastColumnEmpty && placements.Count > 0)
                placements.Add(new AutoSumPlacement(selection.End, new CellRange(new CellAddress(selection.End.Row, selection.Start.Column), new CellAddress(selection.End.Row, selection.End.Column - 1))));
            return placements;
        }

        if (selection.RowCount == 1)
        {
            var right = FirstEmpty(sheet, new CellAddress(selection.Start.Row, selection.End.Column + 1), 0, 1);
            return right is { } spot && HasNumber(sheet, selection) ? [new AutoSumPlacement(spot, selection)] : [];
        }

        var below = selection.End.Row + 1;
        while (below < CellAddress.MaxRows && !IsEmpty(sheet, new CellRange(new CellAddress(below, selection.Start.Column), new CellAddress(below, selection.End.Column))))
            below++;
        return below >= CellAddress.MaxRows ? [] : Totals(sheet, selection, vertical: true, below);
    }

    private static List<AutoSumPlacement> Totals(Worksheet sheet, CellRange body, bool vertical, int at)
    {
        var placements = new List<AutoSumPlacement>();
        var count = vertical ? body.ColumnCount : body.RowCount;
        for (var index = 0; index < count; index++)
        {
            var source = vertical ? Column(body, body.Start.Column + index) : Row(body, body.Start.Row + index);
            if (!HasNumber(sheet, source)) continue;
            placements.Add(new AutoSumPlacement(vertical ? new CellAddress(at, source.Start.Column) : new CellAddress(source.Start.Row, at), source));
        }
        return placements;
    }

    private static CellRange Row(CellRange range, int row) =>
        new(new CellAddress(row, range.Start.Column), new CellAddress(row, range.End.Column));

    private static CellRange Column(CellRange range, int column) =>
        new(new CellAddress(range.Start.Row, column), new CellAddress(range.End.Row, column));

    private static CellAddress? FirstEmpty(Worksheet sheet, CellAddress from, int rowStep, int columnStep)
    {
        for (var at = from; at.IsValid; at = Step(at, rowStep, columnStep))
            if (sheet[at].Value.IsEmpty && !sheet[at].HasFormula) return at;
        return null;
    }

    private static bool IsEmpty(Worksheet sheet, CellRange range)
    {
        for (var row = range.Start.Row; row <= range.End.Row; row++)
            for (var column = range.Start.Column; column <= range.End.Column; column++)
            {
                var cell = sheet[new CellAddress(row, column)];
                if (!cell.Value.IsEmpty || cell.HasFormula) return false;
            }
        return true;
    }

    private static CellRange? Run(Worksheet sheet, CellAddress target, int rowStep, int columnStep)
    {
        var first = new CellAddress(target.Row + rowStep, target.Column + columnStep);
        if (!first.IsValid || !sheet[first].Value.IsNumeric) return null;

        var last = first;
        for (var next = Step(last, rowStep, columnStep); next.IsValid && sheet[next].Value.IsNumeric; next = Step(next, rowStep, columnStep))
            last = next;

        return new CellRange(first, last);
    }

    private static CellAddress Step(CellAddress address, int rowStep, int columnStep) =>
        new(address.Row + rowStep, address.Column + columnStep);

    private static bool HasNumber(Worksheet sheet, CellRange source)
    {
        for (var row = source.Start.Row; row <= source.End.Row; row++)
            for (var column = source.Start.Column; column <= source.End.Column; column++)
                if (sheet[new CellAddress(row, column)].Value.IsNumeric) return true;
        return false;
    }
}
