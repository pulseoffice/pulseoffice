using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class RoundedFrame : Border
{
    private const double Line = 1;

    public RoundedFrame(Control child, Func<DesignTokens.Metrics, double> radius)
    {
        ArgumentNullException.ThrowIfNull(child);
        BorderThickness = new Thickness(Line);
        Content = child;
        Child = new Border { ClipToBounds = true, Child = child }.Sized(CornerRadiusProperty, m => new CornerRadius(Math.Max(0, radius(m) - Line)));
        this.Sized(CornerRadiusProperty, m => new CornerRadius(radius(m)));
        this.Themed(BorderBrushProperty, Palette.Keys.Border);
    }

    public Control Content { get; }

    protected override Type StyleKeyOverride => typeof(Border);
}
