using Avalonia;
using Avalonia.Input;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.GridParts.Gestures;

internal sealed class DeselectionGesture(
    GridViewport viewport, SheetSelection selection, IReadOnlyList<CellRange> from, SheetGridView.GridHit origin) : GridGesture
{
    private SheetGridView.GridHit? _last;

    public override GestureStage Stage => GestureStage.AfterCursor;

    public override void Move(Point point, KeyModifiers modifiers)
    {
        var hit = viewport.HitTest(point);
        if (hit.Part != origin.Part || hit == _last || hit is { Row: < 0, Column: < 0 }) return;
        _last = hit;
        selection.TakeAway(from, Span(viewport, origin, hit));
    }

    public static CellRange Span(GridViewport viewport, SheetGridView.GridHit first, SheetGridView.GridHit last) => first.Part switch
    {
        SheetGridView.GridPart.RowHeader => new CellRange(new CellAddress(first.Row, 0), new CellAddress(last.Row, CellAddress.MaxColumns - 1)),
        SheetGridView.GridPart.ColumnHeader => new CellRange(new CellAddress(0, first.Column), new CellAddress(CellAddress.MaxRows - 1, last.Column)),
        _ => viewport.Sheet?.Merges.Expand(new CellRange(new CellAddress(first.Row, first.Column), new CellAddress(last.Row, last.Column)))
            ?? new CellRange(new CellAddress(first.Row, first.Column), new CellAddress(last.Row, last.Column)),
    };
}
