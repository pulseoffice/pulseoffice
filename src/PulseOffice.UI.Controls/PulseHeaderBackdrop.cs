using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public readonly record struct HeaderBand(double Left, double Right)
{
    public static HeaderBand None { get; } = new(0, 0);

    public double Width => Math.Max(0, Right - Left);

    public HeaderBand StartingAfter(double edge) => edge > Left ? this with { Left = edge } : this;
}

public sealed class PulseHeaderBackdrop : Control
{
    public static readonly StyledProperty<HeaderBand> FreeBandProperty = AvaloniaProperty.Register<PulseHeaderBackdrop, HeaderBand>(nameof(FreeBand));

    public static readonly StyledProperty<Color> StrongProperty = AvaloniaProperty.Register<PulseHeaderBackdrop, Color>(nameof(Strong));

    public static readonly StyledProperty<Color> CompanionProperty = AvaloniaProperty.Register<PulseHeaderBackdrop, Color>(nameof(Companion));

    public static readonly StyledProperty<Color> SoftProperty = AvaloniaProperty.Register<PulseHeaderBackdrop, Color>(nameof(Soft));

    public static readonly StyledProperty<Color> LineProperty = AvaloniaProperty.Register<PulseHeaderBackdrop, Color>(nameof(Line));

    private const double Baseline = 42;

    private const double Reach = 34;

    private const double DrawnRows = 66;

    private const double LowestHeight = 60;

    private const double Clearance = 16;

    private const double TraceWidth = 620;

    private const double BeatWidth = 190;

    private const double BeatFromRight = 400;

    private const double Rounding = 5;

    private readonly IReadOnlyList<Point> _beat =
    [
        new(0, 0), new(0.14, 0), new(0.22, -0.20), new(0.30, 0), new(0.38, 0), new(0.43, 0.20),
        new(0.52, -1), new(0.61, 0.74), new(0.67, 0), new(0.76, 0), new(0.86, -0.30), new(0.96, 0), new(1, 0),
    ];

    private readonly IReadOnlyList<(double Swing, double Strength, double Thickness)> _strands =
    [
        (0.34, 0.28, 1), (0.66, 0.48, 1.2), (1, 1, 1.8),
    ];

    static PulseHeaderBackdrop() => AffectsRender<PulseHeaderBackdrop>(StrongProperty, CompanionProperty, SoftProperty, LineProperty, FreeBandProperty);

    public PulseHeaderBackdrop()
    {
        IsHitTestVisible = false;
        ClipToBounds = true;
        this.Themed(StrongProperty, AccentService.HeaderStrongKey);
        this.Themed(CompanionProperty, AccentService.HeaderCompanionKey);
        this.Themed(SoftProperty, AccentService.HeaderSoftKey);
        this.Themed(LineProperty, AccentService.HeaderLineKey);
    }

    public Color Strong
    {
        get => GetValue(StrongProperty);
        set => SetValue(StrongProperty, value);
    }

    public Color Companion
    {
        get => GetValue(CompanionProperty);
        set => SetValue(CompanionProperty, value);
    }

    public Color Soft
    {
        get => GetValue(SoftProperty);
        set => SetValue(SoftProperty, value);
    }

    public HeaderBand FreeBand
    {
        get => GetValue(FreeBandProperty);
        set => SetValue(FreeBandProperty, value);
    }

    public Color Line
    {
        get => GetValue(LineProperty);
        set => SetValue(LineProperty, value);
    }

    public void LendInkTo(params Control[] foreground)
    {
        this.GetResourceObservable(AccentService.HeaderInkKey).Subscribe(new Avalonia.Reactive.AnonymousObserver<object?>(ink =>
        {
            if (ink is not IBrush) return;
            foreach (var control in foreground) control.Resources[Palette.Keys.TextSecondary] = ink;
        }));
    }

    public override void Render(DrawingContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        var area = new Rect(Bounds.Size);
        if (area.Width <= 0 || area.Height <= 0) return;

        context.FillRectangle(Gradient(new RelativePoint(1, 0, RelativeUnit.Relative), (Strong, 0), (Companion, 1)), area);
        context.FillRectangle(Gradient(new RelativePoint(0, 1, RelativeUnit.Relative), (Faded(Soft, 0), 0), (Faded(Soft, 0.15), 0.2), (Soft, 0.85)), area);
        if (Line.A == 0 || area.Height < LowestHeight) return;

        var rows = Rows();
        if (BeatStart(area.Width, rows) is not { } beat) return;
        var left = Math.Max(FreeBand.Left + Clearance, area.Width - TraceWidth);
        foreach (var (swing, strength, thickness) in _strands)
            context.DrawGeometry(null, Pen(strength * DesignTokens.HeaderLineOpacity, thickness, left, area.Width), Trace(left, area.Width, beat, swing, rows));
    }

    public double? BeatStart(double width, double rows)
    {
        var first = FreeBand.Left + Clearance;
        var last = Math.Min(FreeBand.Right, width) - Clearance - BeatWidth / rows;
        return first > last ? null : Math.Clamp(width - BeatFromRight / rows, first, last);
    }

    private double Rows()
    {
        var metrics = InterfaceMetrics.GetCurrent(this);
        return (metrics.TitleBarHeight + metrics.ControlHeight + metrics.SpacingSmall) / DrawnRows;
    }

    private LinearGradientBrush Gradient(RelativePoint end, params (Color Color, double At)[] stops)
    {
        var brush = new LinearGradientBrush { StartPoint = new RelativePoint(0, 0, RelativeUnit.Relative), EndPoint = end };
        foreach (var (color, at) in stops) brush.GradientStops.Add(new GradientStop(color, at));
        return brush;
    }

    private Pen Pen(double opacity, double thickness, double left, double right)
    {
        var brush = Gradient(new RelativePoint(right, 0, RelativeUnit.Absolute),
            (Faded(Line, 0), 0), (Faded(Line, opacity), 0.4), (Faded(Line, opacity), 0.55), (Faded(Line, 0), 1));
        brush.StartPoint = new RelativePoint(left, 0, RelativeUnit.Absolute);
        return new Pen(brush, thickness, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
    }

    private Color Faded(Color color, double opacity) => new((byte)Math.Round(255 * opacity), color.R, color.G, color.B);

    private StreamGeometry Trace(double left, double right, double start, double swing, double rows)
    {
        var baseline = Baseline * rows;
        var points = _beat.Select(point => new Point(start + point.X * BeatWidth / rows, baseline + point.Y * Reach * rows * swing)).ToList();

        var geometry = new StreamGeometry();
        using var path = geometry.Open();
        path.BeginFigure(new Point(left, baseline), false);
        for (var index = 1; index < points.Count - 1; index++)
        {
            path.LineTo(Towards(points[index], points[index - 1]));
            path.QuadraticBezierTo(points[index], Towards(points[index], points[index + 1]));
        }

        path.LineTo(new Point(right, baseline));
        path.EndFigure(false);
        return geometry;
    }

    private Point Towards(Point corner, Point other)
    {
        var way = (Vector)(other - corner);
        return corner + way * Math.Min(0.4, Rounding / way.Length);
    }
}
