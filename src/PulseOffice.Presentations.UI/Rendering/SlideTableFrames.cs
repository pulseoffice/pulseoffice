using System.Globalization;
using System.Runtime.CompilerServices;
using PulseOffice.Data.UI;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI.Rendering;

public interface ISlideTableFrames
{
    SlideElement Drawn(SlideElement element);

    SlideElement Resized(SlideElement element, DocumentRect bounds);
}

public sealed class StoredTableFrames : ISlideTableFrames
{
    public SlideElement Drawn(SlideElement element) => element;

    public SlideElement Resized(SlideElement element, DocumentRect bounds)
    {
        ArgumentNullException.ThrowIfNull(element);
        return element with { Bounds = bounds };
    }
}

public sealed class SlideTableFrames(ITableRowFit fit) : ISlideTableFrames
{
    private readonly ConditionalWeakTable<ObjectElement, ObjectElement> _drawn = [];

    public SlideTableFrames() : this(new TableRowFit())
    {
    }

    public SlideElement Drawn(SlideElement element) =>
        element is ObjectElement { Content: DataTableObject { Snapshot.Columns.Count: > 0 } table } placed && placed.Bounds.Width.Value > 0
            ? _drawn.GetValue(placed, owner => Fitted(owner, table))
            : element;

    public SlideElement Resized(SlideElement element, DocumentRect bounds)
    {
        ArgumentNullException.ThrowIfNull(element);
        var placed = element with { Bounds = bounds };
        if (bounds.Height == element.Bounds.Height || Drawn(element) is not ObjectElement { Content: DataTableObject table } drawn) return placed;
        var ratio = drawn.Bounds.Height.Value > 0 ? (double)bounds.Height.Value / drawn.Bounds.Height.Value : 1;
        if (!(ratio > 0) || Math.Abs(bounds.Height.Value - drawn.Bounds.Height.Value) <= 1) return placed;

        var rows = table.Snapshot.Rows.Count + (table.Style.HeaderRow ? 1 : 0);
        var heights = Enumerable.Range(0, rows).Select(row => Math.Round(TableMetrics.RowHeight(table, row) * ratio, 2)).ToList();
        return drawn with { Bounds = bounds, Content = table with { Layout = table.Layout with { RowHeights = heights } } };
    }

    private ObjectElement Fitted(ObjectElement placed, DataTableObject table)
    {
        var fitted = fit.Fitted(table, placed.Bounds.Width.ToPoints(), CultureInfo.CurrentCulture);
        var height = new Twip((int)Math.Round(TableMetrics.TotalHeight(fitted) * Twip.PerPoint));
        if (height.Value <= 0 || (ReferenceEquals(fitted, table) && Math.Abs(height.Value - placed.Bounds.Height.Value) <= 1)) return placed;
        return placed with { Content = fitted, Bounds = placed.Bounds with { Height = height } };
    }
}
