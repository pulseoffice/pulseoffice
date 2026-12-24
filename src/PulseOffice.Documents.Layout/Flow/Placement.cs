using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;

namespace PulseOffice.Documents.Layout.Flow;

public sealed record ObjectFrame(PageGeometry Page, double ColumnLeft, double ColumnWidth, double ParagraphTop)
{
    public double ParagraphHeight { get; init; } = double.NaN;

    public double LineHeight { get; init; } = double.NaN;

    public bool EvenPage { get; init; }
}

public interface IObjectPlacement
{
    LayoutRect Place(AnchoredObject item, ObjectFrame frame);

    LayoutRect Within(AnchoredObject item, StoryLines lines, double width);

    LayoutRect Held(AnchoredObject item, LayoutRect rect, LayoutRect limits);
}

public sealed class ObjectPlacement : IObjectPlacement
{
    public LayoutRect Place(AnchoredObject item, ObjectFrame frame)
    {
        var width = item.Size.Width.ToPoints();
        var height = item.Size.Height.ToPoints();
        var start = (0d, frame.Page.Content.X);
        var end = (frame.Page.Content.X + frame.Page.Content.Width, Math.Max(0, frame.Page.Width - frame.Page.Content.X - frame.Page.Content.Width));
        var topMargin = (0d, frame.Page.Content.Y);
        var bottomMargin = (frame.Page.Content.Y + frame.Page.Content.Height, Math.Max(0, frame.Page.Height - frame.Page.Content.Y - frame.Page.Content.Height));
        var (left, across) = item.Placement.Horizontal switch
        {
            HorizontalRelation.InsideMargin => frame.EvenPage ? end : start,
            HorizontalRelation.OutsideMargin => frame.EvenPage ? start : end,
            HorizontalRelation.Page => (0d, frame.Page.Width),
            HorizontalRelation.Margin => (0d, frame.Page.Content.X),
            HorizontalRelation.PageArea => (frame.Page.Content.X, frame.Page.Content.Width),
            HorizontalRelation.EndMargin => (frame.Page.Content.X + frame.Page.Content.Width, Math.Max(0, frame.Page.Width - frame.Page.Content.X - frame.Page.Content.Width)),
            _ => (frame.ColumnLeft, frame.ColumnWidth),
        };
        var (top, down) = item.Placement.Vertical switch
        {
            VerticalRelation.InsideMargin => frame.EvenPage ? bottomMargin : topMargin,
            VerticalRelation.OutsideMargin => frame.EvenPage ? topMargin : bottomMargin,
            VerticalRelation.Page => (0d, frame.Page.Height),
            VerticalRelation.Margin => (0d, frame.Page.Content.Y),
            VerticalRelation.PageArea => (frame.Page.Content.Y, frame.Page.Content.Height),
            VerticalRelation.BottomMargin => (frame.Page.Content.Y + frame.Page.Content.Height, Math.Max(0, frame.Page.Height - frame.Page.Content.Y - frame.Page.Content.Height)),
            VerticalRelation.Line or VerticalRelation.Character => (frame.ParagraphTop, double.IsFinite(frame.LineHeight) ? frame.LineHeight : frame.ParagraphHeight),
            _ => (frame.ParagraphTop, frame.ParagraphHeight),
        };
        var x = Aligned(Sided(item.Placement.HorizontalAlign, frame.EvenPage), left, across, width) ?? left + item.Placement.X.ToPoints();
        var y = Aligned(Upright(item.Placement.VerticalAlign), top, down, height) ?? top + item.Placement.Y.ToPoints();
        return new LayoutRect(x, y, width, height);
    }

    public LayoutRect Within(AnchoredObject item, StoryLines lines, double width)
    {
        var placement = item.Placement;
        var size = (Width: item.Size.Width.ToPoints(), Height: item.Size.Height.ToPoints());
        var (top, down) = placement.Vertical switch
        {
            VerticalRelation.Paragraph or VerticalRelation.ParagraphArea => (lines.Top, lines.Height),
            VerticalRelation.Line or VerticalRelation.Character => (lines.Top, lines.FirstLine),
            _ => (0, double.NaN),
        };
        var x = Aligned(Sided(placement.HorizontalAlign, false), 0, width, size.Width) ?? placement.X.ToPoints();
        var y = Aligned(Upright(placement.VerticalAlign), top, down, size.Height) ?? top + placement.Y.ToPoints();
        return new LayoutRect(x, y, size.Width, size.Height);
    }

    public LayoutRect Held(AnchoredObject item, LayoutRect rect, LayoutRect limits)
    {
        var turned = RotatedRect.Around(rect, item.RotationDegrees);
        var dx = item.Placement.Horizontal is HorizontalRelation.Paragraph or HorizontalRelation.Column or HorizontalRelation.Character
            ? Shift(turned.X, turned.Right, limits.X, limits.Right) : 0;
        var dy = item.Placement.Vertical is VerticalRelation.Paragraph or VerticalRelation.ParagraphArea or VerticalRelation.Line or VerticalRelation.Character
            ? Shift(turned.Y, turned.Bottom, limits.Y, limits.Bottom) : 0;
        return dx == 0 && dy == 0 ? rect : rect.Offset(dx, dy);
    }

    private double Shift(double from, double to, double low, double high)
    {
        if (to > high) return Math.Max(high - to, Math.Min(0, low - from));
        return from < low ? Math.Min(low - from, high - to) : 0;
    }

    private ObjectAlignment Sided(ObjectAlignment alignment, bool even) => alignment switch
    {
        ObjectAlignment.Inside => even ? ObjectAlignment.End : ObjectAlignment.Start,
        ObjectAlignment.Outside => even ? ObjectAlignment.Start : ObjectAlignment.End,
        _ => alignment,
    };

    private ObjectAlignment Upright(ObjectAlignment alignment) => alignment switch
    {
        ObjectAlignment.Inside => ObjectAlignment.Start,
        ObjectAlignment.Outside => ObjectAlignment.End,
        _ => alignment,
    };

    private double? Aligned(ObjectAlignment alignment, double start, double extent, double size) => alignment switch
    {
        ObjectAlignment.Start => start,
        ObjectAlignment.Center when double.IsFinite(extent) => start + (extent - size) / 2,
        ObjectAlignment.End when double.IsFinite(extent) => start + extent - size,
        _ => null,
    };
}

public readonly record struct WrapSegment(double Left, double Right)
{
    public double Width => Right - Left;
}

public readonly record struct OutlinePoint(double X, double Y);

public sealed record WrapObstacle(LayoutRect Rect, WrapMode Mode)
{
    public IReadOnlyList<OutlinePoint>? Outline { get; init; }

    public PulseOffice.Foundation.Units.Margins Spread { get; init; } = PulseOffice.Foundation.Units.Margins.Zero;
}

public interface IObjectOutlines
{
    IReadOnlyList<OutlinePoint>? Outline(AnchoredObject item, LayoutRect rect);
}

public sealed class ObjectOutlines : IObjectOutlines
{
    private const int EllipseSteps = 48;

    public IReadOnlyList<OutlinePoint>? Outline(AnchoredObject item, LayoutRect rect)
    {
        if (!item.WrapContour || item.Anchor is AsCharacterAnchor) return null;
        var unit = item.Contour is { Points.Count: >= 3 } contour
            ? contour.Points.Select(point => new OutlinePoint(point.X, point.Y)).ToList()
            : Derived(item);
        if (unit is null) return null;
        var radians = double.IsFinite(item.RotationDegrees) ? item.RotationDegrees * Math.PI / 180 : 0;
        var cos = Math.Cos(radians);
        var sin = Math.Sin(radians);
        var cx = rect.X + rect.Width / 2;
        var cy = rect.Y + rect.Height / 2;
        return [.. unit.Select(point =>
        {
            var x = (item.FlipHorizontal ? 1 - point.X : point.X) * rect.Width + rect.X - cx;
            var y = (item.FlipVertical ? 1 - point.Y : point.Y) * rect.Height + rect.Y - cy;
            return new OutlinePoint(cx + x * cos - y * sin, cy + x * sin + y * cos);
        })];
    }

    private List<OutlinePoint>? Derived(AnchoredObject item) => item.Content switch
    {
        EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject { Shape: PulseOffice.Drawing.Shapes.ShapeKind.Ellipse } } => Ellipse(),
        EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject { Shape: PulseOffice.Drawing.Shapes.ShapeKind.Triangle } } => [new(0.5, 0), new(1, 1), new(0, 1)],
        EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject { Shape: PulseOffice.Drawing.Shapes.ShapeKind.Diamond } } => [new(0.5, 0), new(1, 0.5), new(0.5, 1), new(0, 0.5)],
        _ => null,
    };

    private List<OutlinePoint> Ellipse() =>
        [.. Enumerable.Range(0, EllipseSteps).Select(step => step * 2 * Math.PI / EllipseSteps).Select(angle => new OutlinePoint(0.5 + 0.5 * Math.Cos(angle), 0.5 + 0.5 * Math.Sin(angle)))];
}

public interface IWrapSegments
{
    IReadOnlyList<WrapSegment> Free(IReadOnlyList<WrapObstacle> obstacles, double columnLeft, double columnWidth, double top, double height);
}

public sealed class WrapSegments(PageFlowOptions options) : IWrapSegments
{
    public IReadOnlyList<WrapSegment> Free(IReadOnlyList<WrapObstacle> obstacles, double columnLeft, double columnWidth, double top, double height)
    {
        var right = columnLeft + columnWidth;
        var free = new List<WrapSegment> { new(columnLeft, right) };
        foreach (var obstacle in obstacles)
        {
            var rect = obstacle.Rect;
            if (rect.Y >= top + height || rect.Bottom <= top || rect.Right <= columnLeft || rect.X >= right) continue;
            if (Extent(obstacle, top, height) is not { } extent) continue;
            var blocked = obstacle.Mode switch
            {
                WrapMode.Through => (WrapSegment?)null,
                WrapMode.None or WrapMode.TopAndBottom => new WrapSegment(columnLeft, right),
                WrapMode.Left => new WrapSegment(extent.Left, right),
                WrapMode.Right => new WrapSegment(columnLeft, extent.Right),
                WrapMode.Optimal => extent.Left - columnLeft >= right - extent.Right ? new WrapSegment(extent.Left, right) : new WrapSegment(columnLeft, extent.Right),
                _ => extent,
            };
            if (blocked is { } cut) free = [.. free.SelectMany(segment => Subtract(segment, cut)).Where(segment => Wide(segment, cut, obstacle.Mode))];
        }
        return [.. free.Where(segment => segment.Width >= options.MinimumWrapWidth).Select(segment => new WrapSegment(segment.Left - columnLeft, segment.Right - columnLeft))];
    }

    private WrapSegment? Extent(WrapObstacle obstacle, double top, double height)
    {
        if (obstacle.Outline is not { Count: >= 3 } outline) return new WrapSegment(obstacle.Rect.X, obstacle.Rect.Right);
        var spread = obstacle.Spread;
        var low = top - spread.Bottom.ToPoints();
        var high = top + height + spread.Top.ToPoints();
        var left = double.PositiveInfinity;
        var right = double.NegativeInfinity;
        for (var i = 0; i < outline.Count; i++)
        {
            var a = outline[i];
            var b = outline[(i + 1) % outline.Count];
            var from = Math.Max(low, Math.Min(a.Y, b.Y));
            var to = Math.Min(high, Math.Max(a.Y, b.Y));
            if (from > to) continue;
            foreach (var y in new[] { from, to })
            {
                var x = Math.Abs(b.Y - a.Y) < 1e-9 ? a.X : a.X + (y - a.Y) * (b.X - a.X) / (b.Y - a.Y);
                var minimum = Math.Abs(b.Y - a.Y) < 1e-9 ? Math.Min(a.X, b.X) : x;
                var maximum = Math.Abs(b.Y - a.Y) < 1e-9 ? Math.Max(a.X, b.X) : x;
                left = Math.Min(left, minimum);
                right = Math.Max(right, maximum);
            }
        }
        if (double.IsInfinity(left)) return null;
        return new WrapSegment(left - spread.Left.ToPoints(), right + spread.Right.ToPoints());
    }

    private bool Wide(WrapSegment segment, WrapSegment cut, WrapMode mode) =>
        mode is not (WrapMode.Parallel or WrapMode.Optimal)
        || segment.Width >= options.MinimumSideGapWidth
        || (segment.Right < cut.Left - 0.01 || segment.Left > cut.Right + 0.01);

    private IEnumerable<WrapSegment> Subtract(WrapSegment segment, WrapSegment cut)
    {
        if (cut.Right <= segment.Left || cut.Left >= segment.Right)
        {
            yield return segment;
            yield break;
        }
        if (cut.Left > segment.Left) yield return new WrapSegment(segment.Left, cut.Left);
        if (cut.Right < segment.Right) yield return new WrapSegment(cut.Right, segment.Right);
    }
}

public sealed record BalanceRequest(IReadOnlyList<FlowItem> Flow, int FlowIndex, int Line, int Offset, int Row, ColumnLayout Columns, double ColumnWidth, double Available)
{
    public double TurnedLimit { get; init; } = double.PositiveInfinity;

    public bool UntilSection { get; init; }
}

public interface IColumnBalancer
{
    double Balance(BalanceRequest request);
}

public sealed class ColumnBalancer(ITableComposer tables, PageFlowOptions options) : IColumnBalancer
{
    public double Balance(BalanceRequest request)
    {
        if (request.UntilSection && !SectionFollows(request)) return request.Available;
        var atoms = Atoms(request);
        if (atoms.Count == 0) return 0;
        var total = atoms.Sum();
        if (total <= 0) return 0;
        var low = Math.Max(atoms.Max(), total / request.Columns.Count);
        var high = total;
        if (low > request.Available || !Fits(atoms, request.Available, request.Columns.Count)) return request.Available;
        high = Math.Min(high, request.Available);
        if (Fits(atoms, low, request.Columns.Count)) return low + 0.01;
        for (var i = 0; i < options.BalanceIterations && high - low > 0.01; i++)
        {
            var middle = (low + high) / 2;
            if (Fits(atoms, middle, request.Columns.Count)) high = middle;
            else low = middle;
        }
        return high + 0.01;
    }

    private bool SectionFollows(BalanceRequest request)
    {
        for (var index = request.FlowIndex; index < request.Flow.Count; index++)
        {
            if (request.Flow[index] is SectionStartItem start) return !start.Section.StartsInNextColumn;
            if (request.Flow[index] is ParagraphEntry { Flow: var flow } && index > request.FlowIndex && (flow.PageBreakBefore || flow.PageStyleName is not null)) return false;
        }
        return false;
    }

    private bool Fits(IReadOnlyList<double> atoms, double height, int columns)
    {
        var column = 0;
        var used = 0.0;
        foreach (var atom in atoms)
        {
            if (used + atom > height + 0.001)
            {
                if (used == 0) return false;
                column++;
                used = 0;
                if (column >= columns) return false;
            }
            used += atom;
        }
        return true;
    }

    private List<double> Atoms(BalanceRequest request)
    {
        var atoms = new List<double>();
        var depth = 0;
        var previousAfter = 0.0;
        var capacity = request.Available * Math.Max(1, request.Columns.Count);
        var gathered = 0.0;
        for (var index = request.FlowIndex; index < request.Flow.Count && gathered <= capacity; index++)
        {
            var item = request.Flow[index];
            if (item is SectionStartItem)
            {
                if (request.UntilSection) break;
                depth++;
            }
            if (item is SectionEndItem)
            {
                if (depth == 0) break;
                depth--;
            }
            if (item is ParagraphEntry entry)
            {
                var first = index == request.FlowIndex;
                var lines = first ? entry.LinesFrom(request.ColumnWidth, request.Offset, request.Line) : entry.Lines(request.ColumnWidth);
                var gap = first && (request.Line > 0 || request.Offset > 0) ? 0 : atoms.Count == 0 ? entry.Flow.SpaceBefore : previousAfter + entry.Flow.SpaceBefore;
                for (var i = 0; i < lines.Count && gathered <= capacity; i++)
                {
                    atoms.Add(lines[i].Height + (i == 0 ? gap : 0));
                    gathered += atoms[^1];
                }
                previousAfter = entry.Flow.SpaceAfter;
            }
            else if (item is TableItem table)
            {
                var placement = tables.Place(table, request.ColumnWidth, request.TurnedLimit);
                var from = index == request.FlowIndex ? request.Row : 0;
                for (var row = from; row < placement.Rows.Count && gathered <= capacity;)
                {
                    var end = Math.Max(row + 1, placement.GroupEnd(row));
                    var height = 0.0;
                    for (var member = row; member < end && member < placement.Rows.Count; member++) height += placement.Rows[member].Height;
                    atoms.Add(height);
                    gathered += height;
                    row = end;
                }
                previousAfter = 0;
            }
        }
        return atoms;
    }
}
