using PulseOffice.Foundation.Units;
using Avalonia;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Recalculation;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.GridParts;

internal sealed class GridViewport
{
    private const double DefaultRowHeaderWidth = 44;

    private readonly SheetObjectEdges _edges = new();
    private readonly IObjectStrokeHit _strokes;
    internal const double CharacterWidth = 12 * 0.6;

    private const double RowHeight = 22;
    private const double DefaultColumnHeaderHeight = 20;
    private const double RowHeaderDigitWidth = 7;
    private const double RowHeaderPadding = 14;

    private readonly CalculationEngine _engine;
    private readonly Func<Size> _bounds;
    private readonly Dictionary<Worksheet, GridGeometry> _geometries = [];
    private readonly GridGeometry _detached;

    public GridViewport(CalculationEngine engine, int sheetIndex, Func<Size> bounds, Outline.IOutlineGutter gutter, IObjectStrokeHit? strokes = null)
    {
        _strokes = strokes ?? new ObjectStrokeHit(new StrokeHit());
        _engine = engine;
        Gutter = gutter;
        _bounds = bounds;
        SheetIndex = sheetIndex;
        _detached = new GridGeometry { DefaultRowHeight = RowHeight };
    }

    public CalculationEngine Engine => _engine;

    public Outline.IOutlineGutter Gutter { get; }

    public int SheetIndex { get; set; }

    public bool ShowHeaders { get; set; } = true;

    public double Zoom { get; set; } = 1;

    private Vector _scroll;
    private Vector _paneScroll;

    public event EventHandler? Moved;

    public Vector Scroll
    {
        get => _scroll;
        set
        {
            if (_scroll == value) return;
            _scroll = value;
            Moved?.Invoke(this, EventArgs.Empty);
        }
    }

    public Vector PaneScroll
    {
        get => _paneScroll;
        set
        {
            if (_paneScroll == value) return;
            _paneScroll = value;
            Moved?.Invoke(this, EventArgs.Empty);
        }
    }

    public Worksheet? Sheet => _engine.SheetAtIndex(SheetIndex);

    public Size Surface
    {
        get
        {
            var bounds = _bounds();
            return new Size(bounds.Width / Zoom, bounds.Height / Zoom);
        }
    }

    public GridGeometry Geometry => GeometryFor(Sheet);

    private GridGeometry GeometryFor(Worksheet? sheet)
    {
        if (sheet is null) return WithHeaders(_detached, null);

        if (_geometries.TryGetValue(sheet, out var geometry)) return WithHeaders(geometry, sheet);

        foreach (var stale in _geometries.Keys.Where(known => !ReferenceEquals(known.Owner, _engine.Workbook)).ToList())
            _geometries.Remove(stale);

        geometry = new GridGeometry(sheet.Layout);
        _geometries[sheet] = geometry;

        return WithHeaders(geometry, sheet);
    }

    private GridGeometry WithHeaders(GridGeometry geometry, Worksheet? sheet)
    {
        geometry.RowGutterWidth = ShowHeaders && sheet is not null ? Gutter.Thickness(sheet, PulseOffice.Sheets.Engine.Operations.StructureAxis.Rows) : 0;
        geometry.ColumnGutterHeight = ShowHeaders && sheet is not null ? Gutter.Thickness(sheet, PulseOffice.Sheets.Engine.Operations.StructureAxis.Columns) : 0;
        geometry.RowHeaderWidth = ShowHeaders ? RowHeaderWidthFor(geometry) + geometry.RowGutterWidth : 0;
        geometry.ColumnHeaderHeight = ShowHeaders ? DefaultColumnHeaderHeight + geometry.ColumnGutterHeight : 0;

        return geometry;
    }

    private double RowHeaderWidthFor(GridGeometry geometry)
    {
        var lastVisibleRow = geometry.RowAt(Math.Max(Scroll.Y, 0) + geometry.FrozenHeight + Surface.Height);
        var digits = (Math.Max(lastVisibleRow, 0) + 1).ToString(System.Globalization.CultureInfo.InvariantCulture).Length;

        return Math.Max(DefaultRowHeaderWidth, digits * RowHeaderDigitWidth + RowHeaderPadding);
    }

    public bool Mirrored => Sheet?.RightToLeft == true;

    public Point ToLocal(Point point)
    {
        var local = new Point(point.X / Zoom, point.Y / Zoom);
        return Mirrored ? local.WithX(Surface.Width - local.X) : local;
    }

    public Rect ToScreen(Rect bounds)
    {
        var x = Mirrored ? Surface.Width - bounds.Right : bounds.X;
        return new Rect(x * Zoom, bounds.Y * Zoom, bounds.Width * Zoom, bounds.Height * Zoom);
    }

    public Avalonia.Media.DrawingContext.PushedState PushMirror(Avalonia.Media.DrawingContext context) =>
        context.PushTransform(Mirrored ? new Matrix(-1, 0, 0, 1, Surface.Width, 0) : Matrix.Identity);

    public Avalonia.Media.DrawingContext.PushedState Unmirrored(Avalonia.Media.DrawingContext context, Rect area) =>
        context.PushTransform(Mirrored ? new Matrix(-1, 0, 0, 1, area.X * 2 + area.Width, 0) : Matrix.Identity);

    public Rect Upright(Rect frame, Rect part) => Mirrored ? part.WithX(frame.X + frame.Right - part.Right) : part;

    public Point Upright(Rect frame, Point point) => Mirrored ? point.WithX(frame.X + frame.Right - point.X) : point;

    public int ColumnsTowards(int step) => Mirrored ? -step : step;

    public double LocalRotation(double degrees) => Mirrored && degrees != 0 ? (360 - degrees) % 360 : degrees;

    public void DrawText(Avalonia.Media.DrawingContext context, Avalonia.Media.FormattedText text, Point origin)
    {
        using (Unmirrored(context, new Rect(origin.X, origin.Y, text.WidthIncludingTrailingWhitespace, text.Height)))
            context.DrawText(text, origin);
    }

    public void DrawOutlinedText(Avalonia.Media.DrawingContext context, Avalonia.Media.FormattedText text, Point origin, Avalonia.Media.IBrush ink)
    {
        if (text.BuildGeometry(origin) is not { } outline)
        {
            context.DrawText(text, origin);
            return;
        }

        context.DrawGeometry(null, new Avalonia.Media.Pen(ink, 0.9), outline);
    }

    public void ApplyFrozenPanes()
    {
        if (Geometry.PanesAreSplit) return;
        var frozen = Sheet?.Frozen ?? FrozenPanes.None;
        if (Geometry.FrozenRows == frozen.Rows && Geometry.FrozenColumns == frozen.Columns) return;
        Geometry.FrozenRows = frozen.Rows;
        Geometry.FrozenColumns = frozen.Columns;
        Scroll = default;
    }

    public void FreezePanes(int rows, int columns)
    {
        if (Sheet is { } sheet) sheet.Frozen = new FrozenPanes(Math.Max(rows, 0), Math.Max(columns, 0));
        Geometry.PanesAreSplit = false;
        Geometry.FrozenRows = Math.Max(rows, 0);
        Geometry.FrozenColumns = Math.Max(columns, 0);

        Scroll = default;
    }

    public void SplitPanes(int rows, int columns)
    {
        Geometry.FrozenRows = rows;
        Geometry.FrozenColumns = columns;
        Geometry.PanesAreSplit = rows > 0 || columns > 0;

        PaneScroll = default;
    }

    public void ApplyRowFilter(Worksheet sheet, IReadOnlySet<int>? hiddenRows)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        if (!ReferenceEquals(sheet.Owner, _engine.Workbook)) return;

        sheet.Layout.ApplyFilteredRows(hiddenRows);
    }

    public Rect GridArea() => new(
        Geometry.RowHeaderWidth, Geometry.ColumnHeaderHeight,
        Math.Max(Surface.Width - Geometry.RowHeaderWidth, 0),
        Math.Max(Surface.Height - Geometry.ColumnHeaderHeight, 0));

    public Rect ScrollableArea()
    {
        var area = GridArea();
        return new Rect(
            area.X + Geometry.FrozenWidth,
            area.Y + Geometry.FrozenHeight,
            Math.Max(area.Width - Geometry.FrozenWidth, 0),
            Math.Max(area.Height - Geometry.FrozenHeight, 0));
    }

    public Rect CellRect(CellAddress address)
    {
        var (x, y, width, height) = Geometry.CellBounds(address);

        var offsetX = address.Column < Geometry.FrozenColumns ? PaneScroll.X : Scroll.X;
        var offsetY = address.Row < Geometry.FrozenRows ? PaneScroll.Y : Scroll.Y;

        return new Rect(
            Geometry.RowHeaderWidth + x - offsetX,
            Geometry.ColumnHeaderHeight + y - offsetY,
            width, height);
    }

    public Rect MergedRect(CellRange region, Vector offset)
    {
        var x = Geometry.RowHeaderWidth + Geometry.ColumnOffset(region.Start.Column) - offset.X;
        var y = Geometry.ColumnHeaderHeight + Geometry.RowOffset(region.Start.Row) - offset.Y;

        var width = Geometry.ColumnOffset(region.End.Column) + Geometry.ColumnWidth(region.End.Column) - Geometry.ColumnOffset(region.Start.Column);
        var height = Geometry.RowOffset(region.End.Row) + Geometry.RowHeight(region.End.Row) - Geometry.RowOffset(region.Start.Row);

        return new Rect(x, y, width, height);
    }

    public Rect MergedRect(CellAddress address)
    {
        if (Sheet?.Merges.At(address) is not { } region) return CellRect(address);

        var start = CellRect(region.Start);
        var end = CellRect(region.End);

        return new Rect(start.X, start.Y, Math.Max(end.Right - start.X, 0), Math.Max(end.Bottom - start.Y, 0));
    }

    public Rect SpanRect(CellRange range)
    {
        var start = CellRect(range.Start);
        var end = CellRect(range.End);
        return new Rect(start.X, start.Y, end.Right - start.X, end.Bottom - start.Y);
    }

    public Rect DocumentBounds(CellAddress address)
    {
        var region = Sheet?.Merges.At(address) ?? new CellRange(address, address);
        var (x, y, _, _) = Geometry.CellBounds(region.Start);
        var (endX, endY, endWidth, endHeight) = Geometry.CellBounds(region.End);

        return new Rect(x, y, endX + endWidth - x, endY + endHeight - y);
    }

    public (int First, int Last) BandRows()
    {
        var first = Math.Max(Geometry.RowAt(PaneScroll.Y), 0);
        var last = first;
        var used = Geometry.RowOffset(first) - PaneScroll.Y;

        while (last < CellAddress.MaxRows - 1 && used < Geometry.FrozenHeight)
        {
            used += Geometry.RowHeight(last);
            last++;
        }

        return (first, last);
    }

    public (int First, int Last) BandColumns()
    {
        var first = Math.Max(Geometry.ColumnAt(PaneScroll.X), 0);
        var last = first;
        var used = Geometry.ColumnOffset(first) - PaneScroll.X;

        while (last < CellAddress.MaxColumns - 1 && used < Geometry.FrozenWidth)
        {
            used += Geometry.ColumnWidth(last);
            last++;
        }

        return (first, last);
    }

    public bool InFrozenColumns(Point point) =>
        Geometry.FrozenColumns > 0 && point.X - Geometry.RowHeaderWidth < Geometry.FrozenWidth;

    public bool InFrozenRows(Point point) =>
        Geometry.FrozenRows > 0 && point.Y - Geometry.ColumnHeaderHeight < Geometry.FrozenHeight;

    private double OffsetXAt(Point point) => InFrozenColumns(point) ? PaneScroll.X : Scroll.X;

    private double OffsetYAt(Point point) => InFrozenRows(point) ? PaneScroll.Y : Scroll.Y;

    public int ColumnBorderAt(Point point) =>
        point.Y < Geometry.ColumnHeaderHeight && point.X >= Geometry.RowHeaderWidth
            ? Geometry.ColumnBorderAt(point.X - Geometry.RowHeaderWidth + OffsetXAt(point))
            : -1;

    public int RowBorderAt(Point point) =>
        point.X < Geometry.RowHeaderWidth && point.Y >= Geometry.ColumnHeaderHeight
            ? Geometry.RowBorderAt(point.Y - Geometry.ColumnHeaderHeight + OffsetYAt(point))
            : -1;

    public Outline.OutlineButton? OutlineButtonAt(Point point)
    {
        if (Sheet is not { } sheet) return null;
        var geometry = Geometry;
        var rows = PulseOffice.Sheets.Engine.Operations.StructureAxis.Rows;
        var columns = PulseOffice.Sheets.Engine.Operations.StructureAxis.Columns;

        if (point.X < geometry.RowGutterWidth)
        {
            if (point.Y >= geometry.ColumnHeaderHeight)
                return Gutter.ToggleAt(sheet, rows, point.X, geometry.RowAt(point.Y - geometry.ColumnHeaderHeight + OffsetYAt(point)));
            return point.Y >= geometry.ColumnGutterHeight ? Gutter.LevelAt(sheet, rows, point.X) : null;
        }

        if (point.Y < geometry.ColumnGutterHeight)
        {
            if (point.X >= geometry.RowHeaderWidth)
                return Gutter.ToggleAt(sheet, columns, point.Y, geometry.ColumnAt(point.X - geometry.RowHeaderWidth + OffsetXAt(point)));
            return point.X >= geometry.RowGutterWidth ? Gutter.LevelAt(sheet, columns, point.Y) : null;
        }

        return null;
    }

    public SheetGridView.GridHit HitTest(Point point)
    {
        var overRowHeader = point.X < Geometry.RowHeaderWidth;
        var overColumnHeader = point.Y < Geometry.ColumnHeaderHeight;

        if (overRowHeader && overColumnHeader) return new SheetGridView.GridHit(SheetGridView.GridPart.Corner, -1, -1);

        if (overRowHeader)
            return new SheetGridView.GridHit(
                SheetGridView.GridPart.RowHeader,
                Geometry.RowAt(point.Y - Geometry.ColumnHeaderHeight + OffsetYAt(point)), -1);

        if (overColumnHeader)
            return new SheetGridView.GridHit(
                SheetGridView.GridPart.ColumnHeader, -1,
                Geometry.ColumnAt(point.X - Geometry.RowHeaderWidth + OffsetXAt(point)));

        var row = Geometry.RowAt(point.Y - Geometry.ColumnHeaderHeight + OffsetYAt(point));
        var column = Geometry.ColumnAt(point.X - Geometry.RowHeaderWidth + OffsetXAt(point));

        return row >= 0 && column >= 0
            ? new SheetGridView.GridHit(SheetGridView.GridPart.Cell, row, column)
            : new SheetGridView.GridHit(SheetGridView.GridPart.Corner, -1, -1);
    }

    public CellAddress? CellAt(Point point) =>
        HitTest(point).Address is { } address ? AnchorOf(address) : null;

    public CellAddress AnchorOf(CellAddress address) =>
        Sheet?.Merges.At(address) is { } region ? region.Start : address;

    public CellAddress AnchorAt(double x, double y)
    {
        var column = Geometry.ColumnAt(Math.Max(0, x - Geometry.RowHeaderWidth + Scroll.X));
        var row = Geometry.RowAt(Math.Max(0, y - Geometry.ColumnHeaderHeight + Scroll.Y));

        return new CellAddress(Math.Max(0, row), Math.Max(0, column));
    }

    public SnapLines CellEdges()
    {
        var area = GridArea();
        return new SnapLines(
            Edges(Math.Max(0, Geometry.ColumnAt(Math.Max(0, Scroll.X))), CellAddress.MaxColumns, column => CellRect(new CellAddress(0, column)).X, area.Right),
            Edges(Math.Max(0, Geometry.RowAt(Math.Max(0, Scroll.Y))), CellAddress.MaxRows, row => CellRect(new CellAddress(row, 0)).Y, area.Bottom));
    }

    private List<double> Edges(int first, int count, Func<int, double> edgeAt, double limit)
    {
        var edges = new List<double>();
        var end = edgeAt(count - 1);
        for (var index = first; index < count; index++)
        {
            var edge = edgeAt(index);
            if (edge > limit || edge >= end && edges.Count > 0 && edges[^1] >= end) break;
            if (edges.Count == 0 || edges[^1] != edge) edges.Add(edge);
        }
        return edges;
    }

    public Rect BoundsOf(PlacedObject placed)
    {
        var anchor = CellRect(placed.Anchor);

        return new Rect(
            anchor.X + GridGeometry.ToPixels(placed.OffsetX),
            anchor.Y + GridGeometry.ToPixels(placed.OffsetY),
            GridGeometry.ToPixels(placed.Size.Width),
            GridGeometry.ToPixels(placed.Size.Height));
    }

    public IEnumerable<(Rect Bounds, Rect Clip)> ObjectPanes(PlacedObject placed)
    {
        var area = GridArea();
        var (x, y, _, _) = Geometry.CellBounds(placed.Anchor);
        var width = GridGeometry.ToPixels(placed.Size.Width);
        var height = GridGeometry.ToPixels(placed.Size.Height);
        var left = Geometry.RowHeaderWidth + x + GridGeometry.ToPixels(placed.OffsetX);
        var top = Geometry.ColumnHeaderHeight + y + GridGeometry.ToPixels(placed.OffsetY);
        var split = new Point(area.X + Geometry.FrozenWidth, area.Y + Geometry.FrozenHeight);

        foreach (var frozenRows in new[] { true, false })
        {
            if (frozenRows && Geometry.FrozenRows == 0) continue;
            foreach (var frozenColumns in new[] { true, false })
            {
                if (frozenColumns && Geometry.FrozenColumns == 0) continue;
                var clipLeft = frozenColumns ? area.X : split.X;
                var clipTop = frozenRows ? area.Y : split.Y;
                var clip = new Rect(clipLeft, clipTop,
                    Math.Max((frozenColumns ? split.X : area.Right) - clipLeft, 0),
                    Math.Max((frozenRows ? split.Y : area.Bottom) - clipTop, 0));
                var bounds = new Rect(
                    left - (frozenColumns ? PaneScroll.X : Scroll.X),
                    top - (frozenRows ? PaneScroll.Y : Scroll.Y),
                    width, height);
                if (bounds.Intersects(clip)) yield return (bounds, clip);
            }
        }
    }

    public bool ShowsObjectAt(PlacedObject placed, Point point) =>
        ObjectPanes(placed).Any(pane => pane.Bounds.Contains(point) && pane.Clip.Contains(point)
            && Upright(pane.Bounds, point) is var upright
            && _strokes.Hits(placed.Content, new StrokeFrame(pane.Bounds.X, pane.Bounds.Y, pane.Bounds.Width, pane.Bounds.Height), upright.X, upright.Y, new StrokeHolder(false, false, RotationOf(placed))));

    public double RotationOf(PlacedObject placed) => placed.Content switch
    {
        ShapeObject shape => shape.RotationDegrees,
        ShapeGroupObject group => group.RotationDegrees,
        PulseOffice.Drawing.Assets.VectorGraphicObject vector => vector.RotationDegrees,
        _ => 0,
    };

    public SheetGridView.ObjectChange ChangeOf(PlacedObject placed, ObjectBox box, double? rotation, bool resizing = false)
    {
        var origin = CellRect(new CellAddress(0, 0));
        box = _edges.Clamp(box, origin.X, origin.Y, resizing);
        var address = AnchorAt(box.X, box.Y);
        var anchor = CellRect(address);

        return new SheetGridView.ObjectChange(
            placed,
            address,
            GridGeometry.ToTwips(box.X - anchor.X),
            GridGeometry.ToTwips(box.Y - anchor.Y),
            new DocumentSize(GridGeometry.ToTwips(box.Width), GridGeometry.ToTwips(box.Height)),
            rotation is { } turned ? LocalRotation(turned) : null);
    }

    public VisibleRange VisibleCells()
    {
        var area = GridArea();
        return Geometry.VisibleCells(Scroll.X, Scroll.Y, area.Width - Geometry.FrozenWidth, area.Height - Geometry.FrozenHeight);
    }

    public int PageRows()
    {
        var area = GridArea();
        var visible = Geometry.VisibleCells(Scroll.X, Scroll.Y, area.Width - Geometry.FrozenWidth, area.Height - Geometry.FrozenHeight);
        return Math.Max(visible.RowCount - 1, 1);
    }

    public int PageColumns()
    {
        var area = GridArea();
        var visible = Geometry.VisibleCells(Scroll.X, Scroll.Y, area.Width - Geometry.FrozenWidth, area.Height - Geometry.FrozenHeight);
        return Math.Max(visible.ColumnCount - 1, 1);
    }

    public void EnsureVisible(CellAddress address)
    {
        var area = GridArea();
        var bounds = DocumentBounds(address);

        if (address.Column >= Geometry.FrozenColumns)
        {
            var left = Geometry.FrozenWidth;

            if (bounds.X < Scroll.X + left) Scroll = Scroll.WithX(Math.Max(bounds.X - left, 0));
            else if (bounds.Right > Scroll.X + area.Width) Scroll = Scroll.WithX(Math.Max(bounds.Right - area.Width, 0));
        }
        else
        {
            Scroll = Scroll.WithX(0);
        }

        if (address.Row >= Geometry.FrozenRows)
        {
            var top = Geometry.FrozenHeight;

            if (bounds.Y < Scroll.Y + top) Scroll = Scroll.WithY(Math.Max(bounds.Y - top, 0));
            else if (bounds.Bottom > Scroll.Y + area.Height) Scroll = Scroll.WithY(Math.Max(bounds.Bottom - area.Height, 0));
        }
        else
        {
            Scroll = Scroll.WithY(0);
        }
    }

    public bool ScrollPane(Point point, Vector delta)
    {
        delta = Across(delta);
        var inRows = InFrozenRows(point);
        var inColumns = InFrozenColumns(point);

        if (!inRows && !inColumns) return false;

        PaneScroll = new Vector(
            inColumns ? Math.Max(PaneScroll.X - delta.X * Geometry.DefaultColumnWidth, 0) : PaneScroll.X,
            inRows ? Math.Max(PaneScroll.Y - delta.Y * RowHeight * 3, 0) : PaneScroll.Y);

        return true;
    }

    public Vector ScrollStep => new(Geometry.DefaultColumnWidth, RowHeight);

    public Vector ScrollLimit
    {
        get
        {
            var geometry = Geometry;
            var area = GridArea();
            var used = Sheet is { LastUsedRow: >= 0, LastUsedColumn: >= 0 } sheet
                ? new CellRange(CellAddress.First, new CellAddress(sheet.LastUsedRow, sheet.LastUsedColumn))
                : (CellRange?)null;
            var (width, height) = geometry.Extent(used);
            return new Vector(
                Limit(width, area.Width, geometry.ColumnOffset(CellAddress.MaxColumns), Scroll.X),
                Limit(height, area.Height, geometry.RowOffset(CellAddress.MaxRows), Scroll.Y));
        }
    }

    private static double Limit(double extent, double page, double sheetEnd, double current)
    {
        var last = Math.Max(sheetEnd - page, 0);
        return Math.Min(Math.Max(Math.Max(extent - page, page), current + 2 * page), last);
    }

    public void ScrollTo(Vector position)
    {
        var geometry = Geometry;
        var area = GridArea();
        Scroll = new Vector(
            Math.Clamp(position.X, 0, Math.Max(geometry.ColumnOffset(CellAddress.MaxColumns) - area.Width, 0)),
            Math.Clamp(position.Y, 0, Math.Max(geometry.RowOffset(CellAddress.MaxRows) - area.Height, 0)));
    }

    public Vector SnappedToCells(Vector position)
    {
        var geometry = Geometry;
        return new Vector(
            Snapped(position.X, Scroll.X, geometry.FrozenWidth, geometry.ColumnAt, geometry.ColumnOffset),
            Snapped(position.Y, Scroll.Y, geometry.FrozenHeight, geometry.RowAt, geometry.RowOffset));
    }

    private double Snapped(double wanted, double current, double frozen, Func<double, int> indexAt, Func<int, double> offsetOf)
    {
        var index = indexAt(Math.Max(wanted, 0) + frozen);
        if (index < 0) return wanted;
        var snapped = offsetOf(index) - frozen;
        return snapped <= current && wanted > current ? offsetOf(index + 1) - frozen : snapped;
    }

    public void ScrollBy(Vector delta)
    {
        delta = Across(delta);
        ScrollTo(new Vector(Scroll.X - delta.X * ScrollStep.X, Scroll.Y - delta.Y * ScrollStep.Y * 3));
    }

    private Vector Across(Vector delta) => Mirrored ? delta.WithX(-delta.X) : delta;
}
