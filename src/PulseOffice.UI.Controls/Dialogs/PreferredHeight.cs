using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Theming;

namespace PulseOffice.UI.Controls.Dialogs;

public sealed class PreferredHeight : Decorator
{
    private readonly double _compactHeight;

    public PreferredHeight(Control child, double compactHeight)
    {
        Child = child ?? throw new ArgumentNullException(nameof(child));
        _compactHeight = compactHeight;
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var height = Math.Min(InterfaceMetrics.GetCurrent(this).Scaled(_compactHeight), availableSize.Height);
        Child?.Measure(availableSize.WithHeight(height));
        return new Size(Child?.DesiredSize.Width ?? 0, height);
    }
}
