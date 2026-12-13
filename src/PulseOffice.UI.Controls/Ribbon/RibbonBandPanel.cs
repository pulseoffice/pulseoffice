using Avalonia;
using Avalonia.Controls;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class RibbonBandPanel(IRibbonBandLayout layout, RibbonBandSpec band, double gap) : Panel
{
    private const int FewestColumns = 2;

    private int _firstRow;
    private int _given;

    public int Columns => Math.Max(Math.Min(FewestColumns, band.Columns), band.Columns - _given);

    public bool Narrow()
    {
        if (Columns <= FewestColumns) return false;
        _given++;
        InvalidateMeasure();
        return true;
    }

    public bool Widen()
    {
        if (_given == 0) return false;
        _given = 0;
        InvalidateMeasure();
        return true;
    }

    public int FirstRow
    {
        get => _firstRow;
        set
        {
            if (_firstRow == value) return;
            _firstRow = value;
            InvalidateArrange();
        }
    }

    public RibbonBandMetrics Metrics(double height) => layout.Measure(height, band with { Columns = Columns }, Children.Count, gap);

    protected override Size MeasureOverride(Size availableSize)
    {
        var metrics = Metrics(availableSize.Height);
        var tile = new Size(metrics.TileWidth, metrics.TileHeight);

        foreach (var child in Children) child.Measure(tile);

        return new Size(metrics.Width, double.IsFinite(availableSize.Height) ? availableSize.Height : 0);
    }

    protected override Size ArrangeOverride(Size finalSize)
    {
        var metrics = Metrics(finalSize.Height);
        var first = layout.Clamp(_firstRow, metrics);

        for (var index = 0; index < Children.Count; index++)
        {
            var shown = layout.Shows(index, first, metrics);
            Children[index].IsVisible = shown;
            if (!shown) continue;

            var column = index % metrics.Columns;
            var row = index / metrics.Columns - first;

            Children[index].Arrange(new Rect(
                column * (metrics.TileWidth + metrics.Gap),
                row * (metrics.TileHeight + metrics.Gap),
                metrics.TileWidth,
                metrics.TileHeight));
        }

        return finalSize;
    }
}
