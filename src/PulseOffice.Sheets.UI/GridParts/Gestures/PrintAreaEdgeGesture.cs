using Avalonia;
using Avalonia.Input;
using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.UI.GridParts.Gestures;

internal sealed class PrintAreaEdgeGesture(
    GridDisplayOptions options,
    IGridSurface surface,
    GridNotifications notifications,
    GridViewport viewport,
    SheetGridView.PrintAreaEdge edge) : GridGesture
{
    public override GestureStage Stage => GestureStage.BeforeDrawing;

    public override bool EndsWithReferencePick => false;

    public override void Move(Point point, KeyModifiers modifiers)
    {
        options.PageBreakPreview = new PageBreakPreview(edge.IsRow, Boundary(point));
        surface.Invalidate();
    }

    public override void Release()
    {
        var to = options.PageBreakPreview?.Index ?? edge.Boundary;
        options.PageBreakPreview = null;
        if (to != edge.Boundary) notifications.PrintAreaResize(new SheetGridView.PrintAreaResize(edge, to));
        surface.Invalidate();
    }

    private int Boundary(Point point)
    {
        var cell = viewport.AnchorAt(point.X, point.Y);
        var rect = viewport.CellRect(cell);
        return edge.IsRow
            ? cell.Row + (point.Y > rect.Center.Y ? 1 : 0)
            : cell.Column + (point.X > rect.Center.X ? 1 : 0);
    }
}
