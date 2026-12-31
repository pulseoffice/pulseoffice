using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.LedgerViewParts;

internal sealed class SheetCursorMemory
{
    private readonly Workbook _workbook;
    private readonly SheetGridView _grid;
    private readonly SheetSelection _selection;

    public SheetCursorMemory(Workbook workbook, SheetGridView grid, SheetSelection selection)
    {
        _workbook = workbook;
        _grid = grid;
        _selection = selection;
        _selection.Changed += (_, _) => Remember();
        _grid.ViewportMoved += (_, _) => Remember();
    }

    public void Restore()
    {
        if (_grid.SheetIndex < 0 || _grid.SheetIndex >= _workbook.Sheets.Count) return;
        var cursor = _workbook.Sheets[_grid.SheetIndex].Cursor;
        var selection = cursor.Selection.Contains(cursor.Active) ? cursor.Selection : CellRange.Single(cursor.Active);
        _selection.SelectAreas([.. cursor.Others, selection], cursor.Active);
        _grid.ScrollToCell(cursor.TopLeft);
        Remember();
    }

    private void Remember()
    {
        if (_grid.SheetIndex < 0 || _grid.SheetIndex >= _workbook.Sheets.Count) return;
        _workbook.Sheets[_grid.SheetIndex].Cursor = new SheetCursor(_selection.Active, _selection.Range, _grid.TopLeftCell)
        {
            Others = [.. _selection.OtherAreas],
        };
    }
}
