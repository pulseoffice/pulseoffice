using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public interface IExternalDataDestination
{
    CellRange Area(CellAddress anchor, int rows, int columns);

    string? RefusalKey(Workbook workbook, Worksheet sheet, CellRange target, CellRange? previous);

    int Overwritten(Worksheet sheet, CellRange target, CellRange? previous);
}

public sealed class ExternalDataDestination : IExternalDataDestination
{
    public CellRange Area(CellAddress anchor, int rows, int columns) => new(anchor, new CellAddress(
        Math.Min(anchor.Row + Math.Max(rows, 1) - 1, CellAddress.MaxRows - 1),
        Math.Min(anchor.Column + Math.Max(columns, 1) - 1, CellAddress.MaxColumns - 1)));

    public string? RefusalKey(Workbook workbook, Worksheet sheet, CellRange target, CellRange? previous)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(sheet);
        if (workbook.Pivots.Any(pivot => string.Equals(pivot.DestinationSheet, sheet.Name, StringComparison.Ordinal)
                && pivot.OutputRange is { } output && output.IntersectsWith(target)))
            return "externalData.refused.pivot";
        if (sheet.Merges.All.Any(merge => merge.IntersectsWith(target) && !Covers(target, merge)))
            return "externalData.refused.merge";
        if (sheet.NonEmptyCellsIn(target).Any(pair => pair.Value.ArrayFormulaRange is { } array && !Covers(target, array)
                && !(previous is { } old && Covers(old, array))))
            return "externalData.refused.array";
        return null;
    }

    public int Overwritten(Worksheet sheet, CellRange target, CellRange? previous)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        return sheet.NonEmptyCellsIn(target).Count(pair => !pair.Value.Value.IsEmpty && !(previous is { } old && old.Contains(pair.Key)));
    }

    private bool Covers(CellRange outer, CellRange inner) => outer.Contains(inner.Start) && outer.Contains(inner.End);
}
