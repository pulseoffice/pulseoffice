using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class IconView : Control
{
    private readonly string _path;
    private Geometry? _geometry;
    private readonly bool _filled;
    private readonly bool _mirrors;

    internal const double StrokeOnGrid = 1.6;

    private Pen? _pen;

    private IconView(IconGeometry icon)
    {
        ArgumentNullException.ThrowIfNull(icon);

        _path = icon.Path;
        _filled = icon.Filled;
        _mirrors = icon.Mirrors;
    }

    protected override bool BypassFlowDirectionPolicies => !_mirrors;

    public IconView(IconGeometry icon, double size) : this(icon)
    {
        Width = size;
        Height = size;
    }

    public IconView(IconGeometry icon, Func<DesignTokens.Metrics, double> size) : this(icon) =>
        this.Sized(WidthProperty, size).Sized(HeightProperty, size);

    public override string ToString() => Avalonia.Automation.AutomationProperties.GetName(this) ?? string.Empty;

    public override void Render(DrawingContext context)
    {
        var brush = Foreground ?? Brushes.Black;

        _geometry ??= Geometry.Parse(_path);

        var side = double.IsFinite(Width) && Width > 0 ? Width : Math.Min(Bounds.Width, Bounds.Height);
        if (side <= 0) return;
        var scale = side / IconGeometry.Grid;
        using var _ = context.PushTransform(Matrix.CreateScale(scale, scale));
        context.DrawGeometry(_filled ? brush : null, _filled ? null : PenFor(brush), _geometry);
    }

    private Pen PenFor(IBrush brush)
    {
        if (_pen is null || !ReferenceEquals(_pen.Brush, brush))
            _pen = new Pen(brush, StrokeOnGrid) { LineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };

        return _pen;
    }

    public static readonly StyledProperty<IBrush?> ForegroundProperty =
    TextElement.ForegroundProperty.AddOwner<IconView>();

    public IBrush? Foreground
    {
        get => GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    static IconView()
    {
        AffectsRender<IconView>(ForegroundProperty, WidthProperty);
    }
}
