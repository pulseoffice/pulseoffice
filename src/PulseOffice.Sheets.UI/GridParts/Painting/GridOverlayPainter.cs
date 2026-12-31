using Avalonia;
using Avalonia.Media;
using Avalonia.Media.Immutable;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.UI.GridParts.Gestures;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.GridParts.Painting;

internal sealed class GridOverlayPainter(
    GridViewport viewport, SheetSelection selection, GridDisplayOptions options, IGridTheme theme, ITraceRuns traces,
    PulseOffice.Sheets.Printing.ISheetAutomaticPageBreaks automaticBreaks)
{
    public Rect ChoiceButtonBounds() => ChoiceButtonBounds(viewport.AnchorOf(selection.Active));

    public Rect ChoiceButtonBounds(CellAddress address)
    {
        var cell = viewport.CellRect(address);
        var size = Math.Min(Math.Max(cell.Height, 12), 22);
        return new Rect(cell.Right + 1, cell.Y + (cell.Height - size) / 2, size, size);
    }

    public Rect FillHandleRect()
    {
        var corner = viewport.CellRect(viewport.Sheet is { } sheet ? sheet.Merges.Expand(selection.Range).End : selection.Range.End);
        const double size = 6;

        return new Rect(corner.Right - size / 2, corner.Bottom - size / 2, size, size);
    }

    public void PaintChoiceButton(DrawingContext context)
    {
        if (viewport.Sheet is null) return;
        var active = viewport.AnchorOf(selection.Active);
        if (selection.IsSingleCell && options.ChoicesAvailable(active)) PaintChoiceButton(context, ChoiceButtonBounds(active));
        foreach (var address in options.StandingChoices())
            if (address != active || !selection.IsSingleCell) PaintChoiceButton(context, ChoiceButtonBounds(address));
    }

    private void PaintChoiceButton(DrawingContext context, Rect box)
    {
        if (!box.Intersects(viewport.GridArea())) return;
        context.FillRectangle(theme.Brush(Palette.Keys.SurfaceRaised, Brushes.White), box, 2);
        context.DrawRectangle(new Pen(theme.Brush(Palette.Keys.Border, Brushes.LightGray)), box, 2);

        var arrow = new StreamGeometry();
        using (var draw = arrow.Open())
        {
            draw.BeginFigure(new Point(box.X + box.Width * 0.3, box.Y + box.Height * 0.42), true);
            draw.LineTo(new Point(box.X + box.Width * 0.7, box.Y + box.Height * 0.42));
            draw.LineTo(new Point(box.Center.X, box.Y + box.Height * 0.66));
            draw.EndFigure(true);
        }
        context.DrawGeometry(theme.Brush(Palette.Keys.TextPrimary, Brushes.Black), null, arrow);
    }

    public void PaintSelection(DrawingContext context, VisibleRange visible, IBrush accent, GridGesture? gesture)
    {
        var fill = new SolidColorBrush(
            (accent as SolidColorBrush)?.Color ?? Colors.SteelBlue, 0.12);

        if (!selection.IsSingleCell)
        {
            var shown = viewport.GridArea();
            using (context.PushClip(shown))
                foreach (var area in selection.DistinctAreas)
                    if (viewport.SpanRect(area) is var box && box.Intersects(shown)) context.FillRectangle(fill, box);
        }

        if (!visible.Contains(selection.Active)) return;

        using (context.PushClip(viewport.GridArea()))
        {
            context.DrawRectangle(new Pen(accent, 2), viewport.MergedRect(selection.Active));

            if ((gesture as FillGesture)?.Preview is { } preview)
                context.DrawRectangle(
                    new Pen(accent, 1) { DashStyle = DashStyle.Dash },
                    viewport.SpanRect(preview));

            if (options.PickingReference)
                foreach (var area in selection.Areas)
                    context.DrawRectangle(new Pen(accent, 2) { DashStyle = DashStyle.Dash }, viewport.SpanRect(area));
            else if (!selection.HasSeveralAreas)
                context.FillRectangle(accent, FillHandleRect());
        }
    }

    private int _copyFramePhase;

    public void AdvanceCopyFrame() => _copyFramePhase = (_copyFramePhase + 1) % 5;

    public void PaintCopyFrames(DrawingContext context, IReadOnlyList<CellRange> areas, IBrush accent)
    {
        using (context.PushClip(viewport.GridArea()))
            foreach (var area in areas)
                context.DrawRectangle(new Pen(accent, 2) { DashStyle = new DashStyle([3, 2], -_copyFramePhase) }, viewport.SpanRect(area));
    }

    public void PaintViewAids(DrawingContext context, VisibleRange visible, IBrush lineBrush, IBrush foreground)
    {
        if (viewport.Sheet is not { } sheet) return;

        if (options.HighlightRowAndColumn) PaintCross(context, CrossTint(foreground));
        PaintPageBreaks(context, sheet, visible);
        if (options.ShowHiddenMarkers) PaintHiddenMarkers(context, sheet, visible, lineBrush);
    }

    public void PaintFound(DrawingContext context, VisibleRange visible, IReadOnlySet<CellAddress> found)
    {
        if (found.Count == 0) return;
        var warning = theme.Brush(Palette.Keys.Warning, theme.Accent);
        var colour = (warning as ISolidColorBrush)?.Color ?? Colors.Transparent;
        var fill = new ImmutableSolidColorBrush(colour, 0.3);
        var frame = new Pen(warning, 1);
        var geometry = viewport.Geometry;
        var bandRows = geometry.FrozenRows > 0 ? viewport.BandRows() : (First: 0, Last: -1);
        var bandColumns = geometry.FrozenColumns > 0 ? viewport.BandColumns() : (First: 0, Last: -1);
        foreach (var address in found)
        {
            var rowShown = address.Row >= visible.FirstRow && address.Row <= visible.LastRow
                || address.Row >= bandRows.First && address.Row <= bandRows.Last;
            var columnShown = address.Column >= visible.FirstColumn && address.Column <= visible.LastColumn
                || address.Column >= bandColumns.First && address.Column <= bandColumns.Last;
            if (!rowShown || !columnShown) continue;
            var cell = viewport.MergedRect(address);
            context.FillRectangle(fill, cell);
            context.DrawRectangle(frame, cell.Deflate(0.5));
        }
    }

    public IBrush CrossTint(IBrush foreground) =>
        new ImmutableSolidColorBrush((foreground as ISolidColorBrush)?.Color ?? Colors.Black, 0.06);

    private void PaintCross(DrawingContext context, IBrush tint)
    {
        var area = viewport.GridArea();
        var active = selection.Active;

        var row = viewport.CellRect(new CellAddress(active.Row, 0));
        var column = viewport.CellRect(new CellAddress(0, active.Column));

        context.FillRectangle(tint, new Rect(area.X, row.Y, area.Width, row.Height));
        context.FillRectangle(tint, new Rect(column.X, area.Y, column.Width, area.Height));
    }

    private void PaintPageBreaks(DrawingContext context, Worksheet sheet, VisibleRange visible)
    {
        var brush = theme.Brush(Palette.Keys.Info, theme.Accent);
        if (!options.ShowPageBreaks)
        {
            ForgetPageBreaks();
            PaintBreakLines(context, new Pen(brush, 1) { DashStyle = DashStyle.Dash }, sheet.RowBreaks, sheet.ColumnBreaks, visible);
            return;
        }

        if (_paginated != sheet)
        {
            ForgetPageBreaks();
            options.AutomaticPageBreaks = sheet.Owner is { } workbook ? automaticBreaks.Of(workbook, sheet) : PulseOffice.Sheets.Printing.SheetPageBreaks.None;
            Follow(sheet);
        }
        var automatic = options.AutomaticPageBreaks;
        var boxes = PageBoxes(automatic.Pages);
        using (boxes.Count == 0 ? null : (IDisposable?)context.PushGeometryClip(Union(boxes)))
        {
            PaintBreakLines(context, new Pen(brush, 1.5) { DashStyle = DashStyle.Dash }, automatic.Rows, automatic.Columns, visible);
            PaintBreakLines(context, new Pen(brush, 2), sheet.RowBreaks, sheet.ColumnBreaks, visible);
        }
        PaintPrintedPages(context, boxes, brush);
        PaintBreakPreview(context);
    }

    private Worksheet? _paginated;

    private void Follow(Worksheet sheet)
    {
        _paginated = sheet;
        sheet.ContentChanged += OnCellChanged;
        sheet.Cleared += OnSheetChanged;
        sheet.RowVisibilityChanged += OnSheetChanged;
        sheet.MergesChanged += OnSheetChanged;
        sheet.Layout.GeometryChanged += OnLayoutChanged;
    }

    public event Action? PageBreaksOutdated;

    private void OnCellChanged(Worksheet sheet, CellAddress address) => Outdate();

    private void OnSheetChanged(Worksheet sheet) => Outdate();

    private void OnLayoutChanged(SheetLayout layout) => Outdate();

    private void Outdate()
    {
        ForgetPageBreaks();
        PageBreaksOutdated?.Invoke();
    }

    public void ForgetPageBreaks()
    {
        if (_paginated is { } sheet)
        {
            sheet.ContentChanged -= OnCellChanged;
            sheet.Cleared -= OnSheetChanged;
            sheet.RowVisibilityChanged -= OnSheetChanged;
            sheet.MergesChanged -= OnSheetChanged;
            sheet.Layout.GeometryChanged -= OnLayoutChanged;
        }
        _paginated = null;
        options.AutomaticPageBreaks = PulseOffice.Sheets.Printing.SheetPageBreaks.None;
    }

    private void PaintBreakLines(DrawingContext context, Pen pen, IEnumerable<int> rows, IEnumerable<int> columns, VisibleRange visible)
    {
        var area = viewport.GridArea();
        foreach (var row in rows)
        {
            if (row < visible.FirstRow || row > visible.LastRow + 1) continue;
            var y = viewport.CellRect(new CellAddress(row, 0)).Y;
            context.DrawLine(pen, new Point(area.X, y), new Point(area.Right, y));
        }

        foreach (var column in columns)
        {
            if (column < visible.FirstColumn || column > visible.LastColumn + 1) continue;
            var x = viewport.CellRect(new CellAddress(0, column)).X;
            context.DrawLine(pen, new Point(x, area.Y), new Point(x, area.Bottom));
        }
    }

    private List<Rect> PageBoxes(IReadOnlyList<CellRange> pages) =>
        [.. pages.Select(page => new Rect(viewport.CellRect(page.Start).TopLeft, viewport.CellRect(page.End).BottomRight))];

    private static Geometry Union(IReadOnlyList<Rect> boxes)
    {
        Geometry union = new RectangleGeometry(boxes[0]);
        for (var index = 1; index < boxes.Count; index++) union = new CombinedGeometry(GeometryCombineMode.Union, union, new RectangleGeometry(boxes[index]));
        return union;
    }

    private void PaintPrintedPages(DrawingContext context, IReadOnlyList<Rect> boxes, IBrush brush)
    {
        if (boxes.Count == 0) return;
        var area = viewport.GridArea();
        var outside = new RectangleGeometry(area);
        Geometry dimmed = outside;
        foreach (var box in boxes) dimmed = new CombinedGeometry(GeometryCombineMode.Exclude, dimmed, new RectangleGeometry(box));
        using (context.PushClip(area))
        {
            using (context.PushOpacity(OutsidePagesOpacity)) context.DrawGeometry(theme.Brush(Palette.Keys.SurfaceSunken, Brushes.Transparent), null, dimmed);
            var border = new Pen(brush, 2);
            for (var index = 0; index < boxes.Count; index++)
            {
                var box = boxes[index];
                if (!box.Intersects(area)) continue;
                context.DrawRectangle(border, box);
                var label = new FormattedText(string.Format(System.Globalization.CultureInfo.CurrentCulture, options.PageLabelFormat, index + 1),
                    System.Globalization.CultureInfo.CurrentCulture, ReadingDirection.Of(options.PageLabelFormat), new Typeface(Typeface.Default.FontFamily, weight: FontWeight.Bold),
                    PageWatermarkSize(box), theme.Brush(Palette.Keys.TextSecondary, theme.Accent));
                var visibleBox = box.Intersect(area);
                using (context.PushOpacity(PageWatermarkOpacity))
                    viewport.DrawText(context, label, new Point(visibleBox.Center.X - label.Width / 2, visibleBox.Center.Y - label.Height / 2));
            }
        }
    }

    internal const double PageWatermarkOpacity = 0.16;

    internal const double OutsidePagesOpacity = 0.85;

    internal static double PageWatermarkSize(Rect box) => Math.Clamp(Math.Min(box.Height / 2.5, box.Width / 4), 28, 160);

    private void PaintBreakPreview(DrawingContext context)
    {
        var area = viewport.GridArea();
        if (options.PageBreakPreview is not { } preview) return;
        var moving = new Pen(theme.Brush(Palette.Keys.Info, theme.Accent), 2.5);
        if (preview.IsRow)
        {
            var y = viewport.CellRect(new CellAddress(preview.Index, 0)).Y;
            context.DrawLine(moving, new Point(area.X, y), new Point(area.Right, y));
        }
        else
        {
            var x = viewport.CellRect(new CellAddress(0, preview.Index)).X;
            context.DrawLine(moving, new Point(x, area.Y), new Point(x, area.Bottom));
        }
    }

    private void PaintHiddenMarkers(DrawingContext context, Worksheet sheet, VisibleRange visible, IBrush lineBrush)
    {
        var pen = new Pen(lineBrush, 2.5);
        var area = viewport.GridArea();

        for (var row = visible.FirstRow; row <= visible.LastRow; row++)
        {
            if (!sheet.Layout.IsRowHidden(row + 1)) continue;

            var y = viewport.CellRect(new CellAddress(row + 1, 0)).Y;
            context.DrawLine(pen, new Point(area.X, y), new Point(area.X + 14, y));
        }

        for (var column = visible.FirstColumn; column <= visible.LastColumn; column++)
        {
            if (!sheet.Layout.IsColumnHidden(column + 1)) continue;

            var x = viewport.CellRect(new CellAddress(0, column + 1)).X;
            context.DrawLine(pen, new Point(x, area.Y), new Point(x, area.Y + 14));
        }
    }

    public void PaintTraceArrows(DrawingContext context)
    {
        if (viewport.Sheet is not { } sheet || sheet.TraceArrows.Count == 0) return;

        foreach (var arrow in sheet.TraceArrows.Where(arrow => arrow.Kind == TraceKind.Invalid))
            PaintInvalidMark(context, viewport.CellRect(arrow.From));

        foreach (var run in traces.Group(sheet.TraceArrows.Where(arrow => arrow.Kind != TraceKind.Invalid)))
        {
            var first = viewport.CellRect(run.From.Start);
            var to = viewport.CellRect(run.To);
            var pen = new Pen(theme.Brush(run.Kind switch
            {
                TraceKind.Dependent => Palette.Keys.Success,
                TraceKind.Error => Palette.Keys.Danger,
                _ => Palette.Keys.Info,
            }, theme.Accent), 1.4);

            if (!run.From.IsSingleCell) context.DrawRectangle(new Pen(pen.Brush, 1), viewport.SpanRect(run.From));
            var start = first.Center;
            var end = EdgeTowards(to, start);
            context.DrawLine(pen, start, end);
            PaintArrowHead(context, pen, start, end);
            context.DrawEllipse(pen.Brush, null, start, 3, 3);
        }
    }

    private Point EdgeTowards(Rect cell, Point from)
    {
        var centre = cell.Center;
        var reach = centre - from;
        var across = Math.Abs(reach.X) < 0.01 ? double.PositiveInfinity : cell.Width / 2 / Math.Abs(reach.X);
        var down = Math.Abs(reach.Y) < 0.01 ? double.PositiveInfinity : cell.Height / 2 / Math.Abs(reach.Y);
        var share = Math.Min(across, down);
        return share >= 1 ? centre : centre - reach * share;
    }

    private void PaintInvalidMark(DrawingContext context, Rect cell)
    {
        var pen = new Pen(theme.Brush(Palette.Keys.Danger, theme.Accent), 1.6);
        var center = new Point(cell.X + cell.Width / 2, cell.Y + cell.Height / 2);
        context.DrawEllipse(null, pen, center, cell.Width / 2 + 4, cell.Height / 2 + 3);
    }

    private void PaintArrowHead(DrawingContext context, IPen pen, Point start, Point end)
    {
        var direction = end - start;
        var length = Math.Sqrt(direction.X * direction.X + direction.Y * direction.Y);

        if (length < 1) return;

        var unit = new Point(direction.X / length, direction.Y / length);
        var normal = new Point(-unit.Y, unit.X);

        const double size = 7;

        var tip = new Point(end.X - unit.X * 2, end.Y - unit.Y * 2);

        var left = new Point(
            tip.X - unit.X * size + normal.X * size / 2.5,
            tip.Y - unit.Y * size + normal.Y * size / 2.5);

        var right = new Point(
            tip.X - unit.X * size - normal.X * size / 2.5,
            tip.Y - unit.Y * size - normal.Y * size / 2.5);

        context.DrawLine(pen, tip, left);
        context.DrawLine(pen, tip, right);
    }
}
