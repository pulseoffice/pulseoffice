using Avalonia;
using Avalonia.Media;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Rich.Bidi;

namespace PulseOffice.Presentations.UI.Rendering;

public sealed record ChromeScene(Rect Target, SlideSize Size, Theme Theme, SlideMaster Master, SlideLayoutTemplate Layout, Color Background);

public sealed class ChromePainter(ISlideChromePlaces places)
{
    private readonly IBrush _darkInk = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromRgb(80, 80, 88));
    private readonly IBrush _lightInk = new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromRgb(200, 200, 210));

    public void Paint(DrawingContext context, SlideChrome chrome, ChromeScene scene)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(scene);
        foreach (var kind in places.Kinds)
            if (chrome.TextOf(kind) is { } text)
                Paint(context, text, places.Of(scene.Master, scene.Layout, kind, scene.Size), scene);
    }

    private void Paint(DrawingContext context, string text, PlaceholderTemplate place, ChromeScene scene)
    {
        var scale = scene.Size.Width.Value == 0 ? 1 : scene.Target.Width / scene.Size.Width.Value;
        var points = scale * Twip.PerPoint;
        var insets = place.Frame.Insets;
        var room = new Rect(
            scene.Target.X + place.Bounds.Left.Value * scale + insets.Left * points,
            scene.Target.Y + place.Bounds.Top.Value * scale + insets.Top * points,
            Math.Max(0, place.Bounds.Width.Value * scale - insets.Horizontal * points),
            Math.Max(0, place.Bounds.Height.Value * scale - insets.Vertical * points));
        var seed = place.Seed;
        var family = seed.MajorFont ? scene.Theme.Fonts.Major : scene.Theme.Fonts.Minor;
        var typeface = new Typeface($"{family}, Inter, Helvetica, Arial", seed.Italic ? FontStyle.Italic : FontStyle.Normal, seed.Bold ? FontWeight.Bold : FontWeight.Normal);
        var rightToLeft = seed.Direction == TextDirection.RightToLeft;
        var formatted = new FormattedText(text, System.Globalization.CultureInfo.CurrentCulture,
            rightToLeft ? FlowDirection.RightToLeft : FlowDirection.LeftToRight, typeface, Math.Max(0.1, seed.FontSize * points), Ink(seed, scene));
        var x = _aligns.Physical(seed.Align, seed.Direction) switch
        {
            TextAlign.Right => room.Right - formatted.Width,
            TextAlign.Center => room.X + (room.Width - formatted.Width) / 2,
            _ => room.X,
        };
        var y = place.Frame.Anchor switch
        {
            TextAnchor.Top => room.Y,
            TextAnchor.Bottom => room.Bottom - formatted.Height,
            _ => room.Y + (room.Height - formatted.Height) / 2,
        };
        context.DrawText(formatted, new Point(x, y));
    }

    private readonly AlignMirroring _aligns = new();

    private IBrush Ink(TextParagraph seed, ChromeScene scene)
    {
        var scheme = scene.Theme.Colors;
        if ((seed.Color ?? (seed.ColorRole is { } role ? scheme.Resolve(role) : null)) is { } own)
            return new Avalonia.Media.Immutable.ImmutableSolidColorBrush(Color.FromUInt32(own));
        var background = scene.Background;
        var luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255.0;
        return luminance > 0.5 ? _darkInk : _lightInk;
    }
}
