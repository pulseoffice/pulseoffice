using Avalonia;
using Avalonia.Media;
using AvaloniaDrawing = Avalonia.Media.Drawing;

namespace PulseOffice.UI.Controls.Printing;

public interface IDrawingInk
{
    Rect Of(AvaloniaDrawing drawing);
}

public sealed class DrawingInk : IDrawingInk
{
    private const double BlurMargin = 2;

    public Rect Of(AvaloniaDrawing drawing)
    {
        ArgumentNullException.ThrowIfNull(drawing);
        if (drawing is not DrawingGroup group) return drawing.GetBounds();

        Rect? inked = null;
        foreach (var child in group.Children)
        {
            var area = Of(child);
            if (area.Width <= 0 && area.Height <= 0) continue;
            inked = inked is { } known ? known.Union(area) : area;
        }
        if (inked is not { } ink) return default;
        if (group.Effect is IBlurEffect blur) ink = ink.Inflate(blur.Radius + BlurMargin);
        if (group.ClipGeometry is { } clip) ink = ink.Intersect(clip.Bounds);
        return group.Transform is { } transform ? ink.TransformToAABB(transform.Value) : ink;
    }
}
