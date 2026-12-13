using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Charts;

public sealed class LandscapeBox : Decorator
{
    private const double HeightToWidth = 0.68;

    protected override Size MeasureOverride(Size availableSize)
    {
        var size = Landscape(availableSize);
        Child?.Measure(size);
        return double.IsInfinity(size.Height) ? Child?.DesiredSize ?? default : new Size(Math.Min(size.Width, availableSize.Width), size.Height);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(Landscape(finalSize)));
        return finalSize;
    }

    private Size Landscape(Size room) =>
        double.IsInfinity(room.Width) ? room : new Size(room.Width, Math.Min(room.Height, room.Width * HeightToWidth));
}
