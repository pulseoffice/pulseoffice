using Avalonia;
using Avalonia.Input;

namespace PulseOffice.Sheets.UI.GridParts.Gestures;

internal sealed class HeaderSelectionGesture(GridViewport viewport, SheetSelection selection, bool rows) : GridGesture
{
    public override GestureStage Stage => GestureStage.AfterCursor;

    public override void Move(Point point, KeyModifiers modifiers)
    {
        var hit = viewport.HitTest(point);
        if (rows && hit.Row >= 0) selection.ExtendToRow(hit.Row);
        else if (!rows && hit.Column >= 0) selection.ExtendToColumn(hit.Column);
    }
}
