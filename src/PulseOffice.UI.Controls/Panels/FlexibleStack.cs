using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Panels;

public sealed class FlexibleStack : Panel
{
    public static readonly StyledProperty<double> SpacingProperty = AvaloniaProperty.Register<FlexibleStack, double>(nameof(Spacing));

    private readonly Control _flexible;
    private readonly Func<DesignTokens.Metrics, double> _usualHeight;

    static FlexibleStack() => AffectsMeasure<FlexibleStack>(SpacingProperty);

    public FlexibleStack(Control flexible, Func<DesignTokens.Metrics, double> usualHeight, params Control[] children)
    {
        _flexible = flexible ?? throw new ArgumentNullException(nameof(flexible));
        _usualHeight = usualHeight ?? throw new ArgumentNullException(nameof(usualHeight));
        Children.AddRange(children);
    }

    public double Spacing
    {
        get => GetValue(SpacingProperty);
        set => SetValue(SpacingProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var used = 0.0;
        var width = 0.0;
        foreach (var child in Shown())
        {
            used += Spacing;
            if (child == _flexible) continue;
            child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            used += child.DesiredSize.Height;
            width = Math.Max(width, child.DesiredSize.Width);
        }

        used = Math.Max(0, used - Spacing);
        _flexible.Measure(new Size(availableSize.Width, Math.Max(0, availableSize.Height - used)));
        var room = Math.Max(0, availableSize.Height - used);
        _height = Math.Min(room, Math.Max(_flexible.DesiredSize.Height, _usualHeight(InterfaceMetrics.GetCurrent(this))));
        return new Size(Math.Max(width, _flexible.DesiredSize.Width), used + _height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var y = 0.0;
        foreach (var child in Shown())
        {
            var height = child == _flexible ? _height : child.DesiredSize.Height;
            child.Arrange(new Rect(0, y, finalSize.Width, height));
            y += height + Spacing;
        }

        return finalSize;
    }

    private double _height;

    public double LeastHeight(double width)
    {
        var used = 0.0;
        foreach (var child in Shown())
        {
            used += Spacing;
            if (child == _flexible) continue;
            child.Measure(new Size(width, double.PositiveInfinity));
            used += child.DesiredSize.Height;
        }
        return Math.Max(0, used - Spacing) + _usualHeight(InterfaceMetrics.GetCurrent(this)) + Margin.Top + Margin.Bottom;
    }

    private IEnumerable<Control> Shown() => Children.Where(child => child.IsVisible);
}
