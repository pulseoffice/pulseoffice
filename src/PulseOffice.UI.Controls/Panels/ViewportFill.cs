using Avalonia;
using Avalonia.Controls;
using Avalonia.LogicalTree;

namespace PulseOffice.UI.Controls.Panels;

public sealed class ViewportFill : Decorator
{
    private readonly ScrollViewer _viewer;

    public ViewportFill(ScrollViewer viewer, Control child)
    {
        _viewer = viewer ?? throw new ArgumentNullException(nameof(viewer));
        Child = child;
        viewer.PropertyChanged += (_, change) =>
        {
            if (change.Property == ScrollViewer.ViewportProperty) InvalidateMeasure();
        };
    }

    private double Room => _viewer.Viewport.Height > 0 ? _viewer.Viewport.Height : double.PositiveInfinity;

    protected override Size MeasureOverride(Size availableSize)
    {
        if (Child is null) return default;
        var room = Room;
        if (!Fills(Child))
        {
            Child.Measure(new Size(availableSize.Width, double.PositiveInfinity));
            var natural = Child.DesiredSize.Height;
            var height = double.IsInfinity(room) ? natural : Math.Max(room, natural);
            Child.Measure(new Size(availableSize.Width, height));
            return new Size(Child.DesiredSize.Width, height);
        }
        room = Math.Max(room, Least(Child, availableSize.Width));
        Child.Measure(new Size(availableSize.Width, room));
        return new Size(Child.DesiredSize.Width, double.IsInfinity(room) ? Child.DesiredSize.Height : room);
    }

    private static bool Fills(Control page) =>
        page.GetLogicalDescendants().Prepend(page).Any(part => part is ScrollViewer or ListBox or TreeView or FlexibleStack);

    private static double Least(Control control, double width)
    {
        var least = 0.0;
        for (Control? part = control; part is not null; part = part switch
        {
            ContentControl { Content: Control inner } => inner,
            Decorator { Child: { } inner } => inner,
            _ => null,
        })
            least = Math.Max(least, part is FlexibleStack stack ? stack.LeastHeight(width - part.Margin.Left - part.Margin.Right) : part.MinHeight);
        return least;
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        Child?.Arrange(new Rect(finalSize));
        return finalSize;
    }
}
