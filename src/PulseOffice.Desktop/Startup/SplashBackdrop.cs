using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Theming;

namespace PulseOffice.Desktop.Startup;

public sealed class SplashBackdrop : Control
{
    private readonly Color Night = Color.Parse(DesignTokens.SplashNight);

    private readonly (Color Color, double Phase, double Speed, double Radius)[] _glows =
    [
        (Color.Parse(ModuleIdentity.Documents.AccentHex), 0.0, 0.21, 0.75),
        (Color.Parse(ModuleIdentity.Sheets.AccentHex), 2.1, 0.17, 0.65),
        (Color.Parse(ModuleIdentity.Presentations.AccentHex), 4.2, 0.19, 0.70),
        (Color.Parse(DesignTokens.ShellAccent), 1.0, 0.13, 0.85),
    ];

    private TimeSpan _elapsed;
    private TimeSpan? _start;
    private bool _running;

    public double Breath => 0.5 + 0.5 * Math.Sin(_elapsed.TotalSeconds * 1.6);

    public event EventHandler? Ticked;

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _running = true;
        RequestFrame();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _running = false;
        base.OnDetachedFromVisualTree(e);
    }

    private void RequestFrame() => TopLevel.GetTopLevel(this)?.RequestAnimationFrame(OnFrame);

    private void OnFrame(TimeSpan now)
    {
        if (!_running) return;
        _start ??= now;
        _elapsed = now - _start.Value;
        InvalidateVisual();
        Ticked?.Invoke(this, EventArgs.Empty);
        RequestFrame();
    }

    public override void Render(DrawingContext context)
    {
        var bounds = new Rect(Bounds.Size);
        context.FillRectangle(new SolidColorBrush(Night), bounds);

        var seconds = _elapsed.TotalSeconds;
        var span = Math.Max(bounds.Width, bounds.Height);
        foreach (var (color, phase, speed, radius) in _glows)
        {
            var angle = phase + seconds * speed;
            var center = new Point(
                bounds.Width * (0.5 + 0.38 * Math.Cos(angle)),
                bounds.Height * (0.5 + 0.42 * Math.Sin(angle * 1.3)));
            var size = span * radius;
            var brush = new RadialGradientBrush
            {
                Center = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                GradientOrigin = new RelativePoint(0.5, 0.5, RelativeUnit.Relative),
                RadiusX = new RelativeScalar(0.5, RelativeUnit.Relative),
                RadiusY = new RelativeScalar(0.5, RelativeUnit.Relative),
                GradientStops =
                {
                    new GradientStop(Color.FromArgb(110, color.R, color.G, color.B), 0),
                    new GradientStop(Color.FromArgb(40, color.R, color.G, color.B), 0.5),
                    new GradientStop(Color.FromArgb(0, color.R, color.G, color.B), 1),
                },
            };
            context.DrawEllipse(brush, null, center, size / 2, size / 2);
        }

        var veil = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(0, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(0, Night.R, Night.G, Night.B), 0.45),
                new GradientStop(Color.FromArgb(200, Night.R, Night.G, Night.B), 1),
            },
        };
        context.FillRectangle(veil, bounds);
    }
}
