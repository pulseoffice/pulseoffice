using Avalonia;
using Avalonia.Input;
using PulseOffice.Document.Slicers;
using PulseOffice.Sheets.UI.GridParts.Input;
using PulseOffice.UI.Controls.Slicers;

namespace PulseOffice.Sheets.UI.GridParts.Gestures;

internal sealed class SlicerGesture(SlicerPointer pointer, PlacedObject placed, SlicerHit start, SlicerChoice choice, GridNotifications notifications, IGridSurface surface) : GridGesture
{
    private int _current = start.Index;

    public PlacedObject Placed => placed;

    public SlicerPreview? Preview => _current == start.Index ? null : new SlicerPreview(Math.Min(start.Index, _current), Math.Max(start.Index, _current));

    public override void Move(Point point, KeyModifiers modifiers)
    {
        var hit = pointer.HitAt(placed, (DataFilterObject)placed.Content, point);
        if (hit.Part != start.Part || hit.Index == _current) return;
        _current = hit.Index;
        surface.Invalidate();
    }

    public override void Release() =>
        notifications.Slicer(new SlicerRequest(placed, start.Part, Math.Min(start.Index, _current), Math.Max(start.Index, _current), choice));
}
