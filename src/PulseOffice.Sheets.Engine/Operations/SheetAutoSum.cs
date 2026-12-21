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
        var row = selection.End.Row + 1;
        if (row >= CellAddress.MaxRows) return [];

        var placements = new List<AutoSumPlacement>();
        for (var column = selection.Start.Column; column <= selection.End.Column; column++)
        {
            var source = new CellRange(new CellAddress(selection.Start.Row, column), new CellAddress(selection.End.Row, column));
            if (HasNumber(sheet, source)) placements.Add(new AutoSumPlacement(new CellAddress(row, column), source));
        }

        return placements;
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
            if (sheet[new CellAddress(row, source.Start.Column)].Value.IsNumeric) return true;
        return false;
    }
}
