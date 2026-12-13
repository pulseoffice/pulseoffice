using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls;

public sealed class RoundedFrame : Border
{
    private const double Line = 1;

    public RoundedFrame(Control child, double radius)
    {
        ArgumentNullException.ThrowIfNull(child);
        BorderThickness = new Thickness(Line);
        CornerRadius = new CornerRadius(radius);
        Content = child;
        Child = new Border { CornerRadius = new CornerRadius(Math.Max(0, radius - Line)), ClipToBounds = true, Child = child };
        this.Themed(BorderBrushProperty, Palette.Keys.Border);
    }

    public Control Content { get; }

    protected override Type StyleKeyOverride => typeof(Border);
}
