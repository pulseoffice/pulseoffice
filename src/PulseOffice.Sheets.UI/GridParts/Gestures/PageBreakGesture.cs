using Avalonia;
using Avalonia.Input;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.GridParts.Gestures;

internal sealed class PageBreakGesture(
    GridDisplayOptions options,
    IGridSurface surface,
    GridNotifications notifications,
    GridViewport viewport,
    bool isRow,
    int from,
    bool manual) : GridGesture
{
    public override GestureStage Stage => GestureStage.BeforeDrawing;

    public override bool EndsWithReferencePick => false;

    public override void Move(Point point, KeyModifiers modifiers)
    {
        options.PageBreakPreview = new PageBreakPreview(isRow, Boundary(point));
        surface.Invalidate();
    }

    public override void Release()
    {
        var to = options.PageBreakPreview?.Index ?? from;
        options.PageBreakPreview = null;
        if (to != from) notifications.PageBreak(new SheetGridView.PageBreakMove(isRow, from, to, manual));
        surface.Invalidate();
    }

    private int Boundary(Point point)
    {
        var cell = viewport.AnchorAt(point.X, point.Y);
        var rect = viewport.CellRect(cell);
        return isRow
            ? cell.Row + (point.Y > rect.Center.Y ? 1 : 0)
            : cell.Column + (point.X > rect.Center.X ? 1 : 0);
    }
}
