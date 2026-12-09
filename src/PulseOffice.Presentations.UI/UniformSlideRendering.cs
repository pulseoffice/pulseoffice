using Avalonia;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed record UniformSlideFrame(Rect Full, Matrix Transform);

public sealed class UniformSlideRendering
{
    public UniformSlideFrame Plan(SlideSize size, Rect target)
    {
        var full = new Rect(0, 0, size.Width.Value / SlideView.TwipsPerPixel, size.Height.Value / SlideView.TwipsPerPixel);
        if (full.Width <= 0 || full.Height <= 0) return new UniformSlideFrame(target, Matrix.Identity);
        var factor = target.Width / full.Width;
        return new UniformSlideFrame(full, Matrix.CreateScale(factor, factor) * Matrix.CreateTranslation(target.X, target.Y));
    }
}
