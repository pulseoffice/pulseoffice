using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.Presentations.UI.Design;

public sealed record FooterPlaceholderBox(ChromeKind Kind, double Left, double Top, double Width, double Height, bool Active);

public sealed record FooterPlaceholderScene(SlideMaster Master, SlideLayoutTemplate Layout, SlideSize Size, MasterElements Shown)
{
    public Slide? Slide { get; init; }
}

public sealed class FooterPlaceholderOverlay : Canvas
{
    public FooterPlaceholderOverlay(ISlideChromePlaces places, FooterPlaceholderScene scene, double width, double height)
    {
        ArgumentNullException.ThrowIfNull(places);
        ArgumentNullException.ThrowIfNull(scene);
        this.KeepsLeftToRight();
        Width = width;
        Height = height;
        IsHitTestVisible = false;
        Boxes = [.. places.Kinds.Select(kind => Box((scene.Slide is { } slide ? places.Of(scene.Master, slide, kind, scene.Size) : places.Of(scene.Master, scene.Layout, kind, scene.Size)).Bounds, scene, kind))];
        foreach (var box in Boxes)
        {
            var mark = new Border
            {
                Width = box.Width * width,
                Height = Math.Max(6, box.Height * height),
                BorderThickness = new Thickness(box.Active ? 2 : 1),
                CornerRadius = new CornerRadius(2),
                Opacity = box.Active ? 1 : 0.6,
                Background = Brushes.Transparent,
            }.Themed(Border.BorderBrushProperty, box.Active ? "PulseAccent" : Palette.Keys.BorderStrong);
            SetLeft(mark, box.Left * width);
            SetTop(mark, Math.Min(height - mark.Height, box.Top * height));
            Children.Add(mark);
        }
    }

    public IReadOnlyList<FooterPlaceholderBox> Boxes { get; }

    private FooterPlaceholderBox Box(PulseOffice.Foundation.Units.DocumentRect bounds, FooterPlaceholderScene scene, ChromeKind kind)
    {
        double width = Math.Max(1, scene.Size.Width.Value);
        double height = Math.Max(1, scene.Size.Height.Value);
        var active = kind switch
        {
            ChromeKind.Date => scene.Shown.Date,
            ChromeKind.Footer => scene.Shown.Footer,
            _ => scene.Shown.SlideNumber,
        };
        return new FooterPlaceholderBox(kind, bounds.Left.Value / width, bounds.Top.Value / height, bounds.Width.Value / width, bounds.Height.Value / height, active);
    }
}
