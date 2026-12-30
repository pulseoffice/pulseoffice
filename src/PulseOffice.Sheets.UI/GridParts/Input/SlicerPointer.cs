using Avalonia;
using Avalonia.Input;
using PulseOffice.Document.Slicers;
using PulseOffice.Sheets.UI.GridParts.Gestures;
using PulseOffice.UI.Controls.Slicers;

namespace PulseOffice.Sheets.UI.GridParts.Input;

internal sealed class SlicerPointer(GridViewport viewport, GridRenderServices services, GridObjectSelection objects, GridNotifications notifications, IGridSurface surface)
{
    public (SlicerHit Hit, bool Handled, GridGesture? Gesture) Press(PlacedObject placed, Point point, KeyModifiers modifiers)
    {
        if (placed.Content is not DataFilterObject content || modifiers.HasFlag(KeyModifiers.Alt)) return (default, false, null);
        var hit = HitAt(placed, content, point);
        if (hit.Part is SlicerPart.None or SlicerPart.Body) return (hit, false, null);

        objects.Select(placed);
        if (hit.Part is SlicerPart.Item or SlicerPart.Period)
            return (hit, true, new SlicerGesture(this, placed, hit, ChoiceOf(modifiers), notifications, surface));
        notifications.Slicer(new SlicerRequest(placed, hit.Part, hit.Index, hit.Index, SlicerChoice.Replace));
        return (hit, true, null);
    }

    public bool Scroll(PlacedObject placed, Vector delta)
    {
        if (placed.Content is not DataFilterObject || delta.Y == 0) return false;
        notifications.Slicer(new SlicerRequest(placed, delta.Y > 0 ? SlicerPart.ScrollBack : SlicerPart.ScrollForward, -1, -1, SlicerChoice.Replace));
        return true;
    }

    public SlicerHit HitAt(PlacedObject placed, DataFilterObject content, Point point)
    {
        var bounds = viewport.BoundsOf(placed);
        var size = new Size(placed.Size.Width.ToPoints(), placed.Size.Height.ToPoints());
        if (bounds.Width <= 0 || bounds.Height <= 0 || size.Width <= 0) return default;
        var scale = bounds.Width / size.Width;
        point = viewport.Upright(bounds, point);
        var across = (point.X - bounds.X) / scale;
        return services.SlicerRenderer.Layout.Hit(content, size, new Point(viewport.Mirrored ? size.Width - across : across, (point.Y - bounds.Y) / scale));
    }

    private SlicerChoice ChoiceOf(KeyModifiers modifiers) =>
        modifiers.HasFlag(PulseOffice.UI.Controls.Shortcuts.ShortcutGesture.Primary) ? SlicerChoice.Toggle
        : modifiers.HasFlag(KeyModifiers.Shift) ? SlicerChoice.Extend
        : SlicerChoice.Replace;
}
