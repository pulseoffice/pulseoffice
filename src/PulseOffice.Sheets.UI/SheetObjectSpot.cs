using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI;

public interface ISheetObjectSpot
{
    CellAddress For(Worksheet sheet, CellRange selection, VisibleRange? visible, DocumentSize size);
}

public sealed class FreeSheetObjectSpot : ISheetObjectSpot
{
    public CellAddress For(Worksheet sheet, CellRange selection, VisibleRange? visible, DocumentSize size)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var start = selection.Start;
        var candidates = new[]
        {
            start,
            new CellAddress(start.Row, selection.End.Column + 1),
            new CellAddress(selection.End.Row + 1, start.Column),
        }.Concat(Scan(visible));

        foreach (var candidate in candidates)
            if (Within(candidate, visible) && Free(sheet, Covered(sheet, candidate, size), visible))
                return candidate;

        return visible is { } shown && !shown.Contains(start) ? new CellAddress(shown.FirstRow, shown.FirstColumn) : start;
    }

    private static IEnumerable<CellAddress> Scan(VisibleRange? visible)
    {
        if (visible is not { } shown) yield break;
        for (var row = shown.FirstRow; row <= shown.LastRow; row++)
            for (var column = shown.FirstColumn; column <= shown.LastColumn; column++)
                yield return new CellAddress(row, column);
    }

    private static bool Within(CellAddress cell, VisibleRange? visible) => cell.IsValid && (visible is not { } shown || shown.Contains(cell));

    private static CellRange Covered(Worksheet sheet, CellAddress anchor, DocumentSize size)
    {
        var (column, width) = (anchor.Column, 0);
        while (width < size.Width.Value && column < CellAddress.MaxColumns - 1) width += sheet.Layout.ColumnWidth(column++).Value;
        var (row, height) = (anchor.Row, 0);
        while (height < size.Height.Value && row < CellAddress.MaxRows - 1) height += sheet.Layout.RowHeight(row++).Value;
        return new CellRange(anchor, new CellAddress(Math.Max(anchor.Row, row - 1), Math.Max(anchor.Column, column - 1)));
    }

    private static bool Free(Worksheet sheet, CellRange area, VisibleRange? visible) =>
        (visible is not { } shown || (area.End.Row <= shown.LastRow && area.End.Column <= shown.LastColumn))
        && Blank(sheet, area)
        && !sheet.Objects.Any(placed => area.Contains(placed.Anchor));

    private static bool Blank(Worksheet sheet, CellRange area)
    {
        for (var row = area.Start.Row; row <= area.End.Row; row++)
            for (var column = area.Start.Column; column <= area.End.Column; column++)
                if (!sheet.IsBlank(new CellAddress(row, column))) return false;
        return true;
    }
}
