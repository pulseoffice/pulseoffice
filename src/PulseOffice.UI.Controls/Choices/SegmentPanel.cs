using Avalonia;
using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Choices;

public sealed class SegmentPanel : Panel
{
    public const double Gap = 2;

    private int _columns;

    protected override Size MeasureOverride(Size availableSize)
    {
        var count = Children.Count;
        if (count == 0) return default;
        foreach (var child in Children) child.Measure(Size.Infinity);

        var row = Children.Sum(child => child.DesiredSize.Width) + Gap * (count - 1);
        var tallest = Children.Max(child => child.DesiredSize.Height);
        if (row <= availableSize.Width)
        {
            _columns = 0;
            return new Size(row, tallest);
        }

        var widest = Children.Max(child => child.DesiredSize.Width);
        _columns = EvenColumns(count, (int)((availableSize.Width + Gap) / (widest + Gap)));
        var width = Math.Min(availableSize.Width, _columns * (widest + Gap) - Gap);
        var cell = new Size(CellWidth(width), double.PositiveInfinity);
        foreach (var child in Children) child.Measure(cell);
        var height = Children.Max(child => child.DesiredSize.Height);
        return new Size(width, Rows(count) * (height + Gap) - Gap);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        if (_columns == 0)
        {
            var x = 0.0;
            foreach (var child in Children)
            {
                child.Arrange(new Rect(x, 0, child.DesiredSize.Width, finalSize.Height));
                x += child.DesiredSize.Width + Gap;
            }

            return finalSize;
        }

        var width = CellWidth(finalSize.Width);
        var height = (finalSize.Height + Gap) / Rows(Children.Count) - Gap;
        for (var index = 0; index < Children.Count; index++)
            Children[index].Arrange(new Rect(index % _columns * (width + Gap), index / _columns * (height + Gap), width, Math.Max(0, height)));
        return finalSize;
    }

    private double CellWidth(double width) => Math.Max(0, (width + Gap) / _columns - Gap);

    private int Rows(int count) => (count + _columns - 1) / _columns;

    private static int EvenColumns(int count, int fitting)
    {
        for (var columns = Math.Min(count, fitting); columns > 1; columns--)
            if (count % columns == 0) return columns;
        return count > 4 && fitting > 1 ? fitting : 1;
    }
}
