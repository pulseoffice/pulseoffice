using Avalonia;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

internal readonly record struct ElementPlacement(Rect Bounds, double Scale, Size Slide = default)
{
    public Matrix Animated(ElementVisual visual) => Animated(visual, Bounds.Center);

    public Matrix Animated(ElementVisual visual, Point centre)
    {
        var dx = visual.OffsetX * Scale + visual.SlideShiftX * Slide.Width + visual.OwnShiftX * Bounds.Width;
        var dy = visual.OffsetY * Scale + visual.SlideShiftY * Slide.Height + visual.OwnShiftY * Bounds.Height;
        if (visual.Scale == 1 && visual.Stretch is null && visual.Rotation == 0) return Matrix.CreateTranslation(dx, dy);

        var (stretchX, stretchY) = visual.Stretch ?? (1, 1);
        return Matrix.CreateTranslation(-centre.X, -centre.Y)
            * Matrix.CreateScale(visual.Scale * stretchX, visual.Scale * stretchY)
            * Matrix.CreateRotation(visual.Rotation * Math.PI / 180.0)
            * Matrix.CreateTranslation(centre.X + dx, centre.Y + dy);
    }

    public Matrix Rotated(double degrees)
    {
        var centre = Bounds.Center;
        return Matrix.CreateTranslation(-centre.X, -centre.Y)
            * Matrix.CreateRotation(degrees * Math.PI / 180.0)
            * Matrix.CreateTranslation(centre.X, centre.Y);
    }
}
