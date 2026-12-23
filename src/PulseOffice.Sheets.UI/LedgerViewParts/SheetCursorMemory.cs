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
        var corner = (cursor.Active.Row == selection.Start.Row || cursor.Active.Row == selection.End.Row)
            && (cursor.Active.Column == selection.Start.Column || cursor.Active.Column == selection.End.Column);
        var anchor = corner ? cursor.Active : selection.Start;
        _selection.MoveTo(anchor);
        if (!selection.IsSingleCell)
            _selection.ExtendTo(new CellAddress(
                anchor.Row == selection.Start.Row ? selection.End.Row : selection.Start.Row,
                anchor.Column == selection.Start.Column ? selection.End.Column : selection.Start.Column));
        _grid.ScrollToCell(cursor.TopLeft);
        Remember();
    }

    private void Remember()
    {
        if (_grid.SheetIndex < 0 || _grid.SheetIndex >= _workbook.Sheets.Count) return;
        _workbook.Sheets[_grid.SheetIndex].Cursor = new SheetCursor(_selection.Active, _selection.Range, _grid.TopLeftCell);
    }
}
