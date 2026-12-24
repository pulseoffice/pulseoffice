using Avalonia;
using Avalonia.Media;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

public sealed record UniformSlideFrame(Rect Full, Matrix Transform);

public sealed record SlideScenery(Slide Slide, SlideSize Size, Theme Theme, SlideMaster Master, SlidePalette Palette)
{
    public Func<string, ElementVisual>? Visuals { get; init; }

    public SlideChrome Chrome { get; init; }

    public TextFields Fields { get; init; }
}

public sealed class UniformSlideRendering
{
    private readonly TextOptions _smallText = new()
    {
        TextRenderingMode = TextRenderingMode.Antialias,
        TextHintingMode = TextHintingMode.None,
        BaselinePixelAlignment = BaselinePixelAlignment.Unaligned,
    };

    public UniformSlideFrame Plan(SlideSize size, Rect target)
    {
        var full = new Rect(0, 0, size.Width.Value / SlideView.TwipsPerPixel, size.Height.Value / SlideView.TwipsPerPixel);
        if (full.Width <= 0 || full.Height <= 0) return new UniformSlideFrame(target, Matrix.Identity);
        var factor = target.Width / full.Width;
        return new UniformSlideFrame(full, Matrix.CreateScale(factor, factor) * Matrix.CreateTranslation(target.X, target.Y));
    }

    public void Render(DrawingContext context, ISlideRenderer renderer, SlideScenery scenery, Rect target)
    {
        ArgumentNullException.ThrowIfNull(renderer);
        ArgumentNullException.ThrowIfNull(scenery);
        var frame = Plan(scenery.Size, target);
        using (context.PushTextOptions(_smallText))
        using (context.PushTransform(frame.Transform))
            renderer.Render(context, scenery.Slide, scenery.Size, frame.Full, scenery.Theme, scenery.Master,
                scenery.Palette with { Placeholder = Colors.Transparent, Border = Colors.Transparent, ShownScale = frame.Transform.M11 }, scenery.Visuals, scenery.Chrome, scenery.Fields);
    }
}
