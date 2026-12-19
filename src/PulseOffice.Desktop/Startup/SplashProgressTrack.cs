using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed class SplashProgressTrack : Control
{
    private readonly Color _accent = Color.Parse(DesignTokens.ShellAccent);

    private double _shown;

    public double Target { get; set; }

    public void Advance()
    {
        var gap = Target - _shown;
        if (Math.Abs(gap) < 0.0005) _shown = Target;
        else _shown += gap * 0.12;
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        var height = Bounds.Height;
        var track = new Rect(0, 0, Bounds.Width, height);
        var radius = height / 2;
        context.DrawRectangle(new SolidColorBrush(Color.FromArgb(38, 255, 255, 255)), null, track, radius, radius);

        var width = Bounds.Width * Math.Clamp(_shown, 0, 1);
        if (width < height) return;

        var fill = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Absolute),
            EndPoint = new RelativePoint(Bounds.Width, 0, RelativeUnit.Absolute),
            GradientStops =
            {
                new GradientStop(Color.Parse(ModuleIdentity.Documents.AccentHex), 0),
                new GradientStop(Color.Parse(DesignTokens.ShellAccent), 0.35),
                new GradientStop(Color.Parse(ModuleIdentity.Sheets.AccentHex), 0.7),
                new GradientStop(Color.Parse(ModuleIdentity.Presentations.AccentHex), 1),
            },
        };
        var bar = new Rect(0, 0, width, height);
        context.DrawRectangle(fill, null, bar, radius, radius,
            new BoxShadows(new BoxShadow { Blur = 12, Spread = 1, Color = Color.FromArgb(150, _accent.R, _accent.G, _accent.B) }));
    }
}
