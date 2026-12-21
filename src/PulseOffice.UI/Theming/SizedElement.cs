using Avalonia;
using Avalonia.Controls;
using Avalonia.Reactive;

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

    public static T SizedColumns<T>(this T grid, string compactColumns)
        where T : Grid
    {
        ArgumentNullException.ThrowIfNull(grid);
        grid.ColumnDefinitions = new ColumnDefinitions(compactColumns);
        var compact = grid.ColumnDefinitions.Select(column => column.Width).ToList();
        grid.GetObservable(InterfaceMetrics.CurrentProperty).Subscribe(new AnonymousObserver<DesignTokens.Metrics>(metrics =>
        {
            for (var index = 0; index < compact.Count; index++)
                if (compact[index].IsAbsolute) grid.ColumnDefinitions[index].Width = new GridLength(metrics.Scaled(compact[index].Value));
        }));
        return grid;
    }
}
