using Avalonia;
using Avalonia.Layout;

namespace PulseOffice.UI.Theming;

public sealed class InterfaceMetrics : AvaloniaObject
{
    public static readonly AttachedProperty<DesignTokens.Metrics> CurrentProperty =
        AvaloniaProperty.RegisterAttached<InterfaceMetrics, StyledElement, DesignTokens.Metrics>(
            "Current", DesignTokens.For(InterfaceDensity.Compact), inherits: true);

    static InterfaceMetrics() => CurrentProperty.Changed.AddClassHandler<Layoutable>((element, _) =>
    {
        element.InvalidateMeasure();
        element.InvalidateVisual();
    });

    private InterfaceMetrics() { }

    public static DesignTokens.Metrics GetCurrent(StyledElement element) => element.GetValue(CurrentProperty);

    public static void SetCurrent(StyledElement element, DesignTokens.Metrics metrics) => element.SetValue(CurrentProperty, metrics);
}
