using Avalonia;

namespace PulseOffice.UI.Theming;

public static class SizedElement
{
    public static T Sized<T, TValue>(this T element, AvaloniaProperty<TValue> property, Func<DesignTokens.Metrics, TValue> size)
        where T : StyledElement
    {
        ArgumentNullException.ThrowIfNull(element);
        ArgumentNullException.ThrowIfNull(property);
        ArgumentNullException.ThrowIfNull(size);

        element.Bind(property, element.GetObservable(InterfaceMetrics.CurrentProperty, size));
        return element;
    }
}
