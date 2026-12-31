using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

public interface ILedgerSelectionKinds
{
    SelectionKind Of(Workbook workbook, int sheetIndex, IReadOnlyList<CellRange> areas, PlacedObject? placed);
}

public sealed class LedgerSelectionKinds(IObjectSelectionKinds objects) : ILedgerSelectionKinds
{
    public SelectionKind Of(Workbook workbook, int sheetIndex, IReadOnlyList<CellRange> areas, PlacedObject? placed)
    {
        ArgumentNullException.ThrowIfNull(workbook);
        ArgumentNullException.ThrowIfNull(areas);

        var cells = areas[^1];
        var kind = areas.Count == 1 && cells.IsSingleCell ? SelectionKind.Cell : SelectionKind.CellRange;
        if (placed is not null) return kind | objects.KindOf(placed.Content);
        if (sheetIndex < 0 || sheetIndex >= workbook.Sheets.Count) return kind;

        if (workbook.DatabaseRanges.At(sheetIndex, cells.Start) is not null) kind |= SelectionKind.Table;

        var sheet = workbook.Sheets[sheetIndex].Name;
        if (workbook.Pivots.Any(pivot => pivot.DestinationSheet == sheet && pivot.OutputRange is { } output && output.Contains(cells.Start)))
            kind |= SelectionKind.PivotTable;

        return kind;
    }
}
