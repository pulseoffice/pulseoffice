using PulseOffice.UI.Theming;
using PulseOffice.Foundation.Zoom;
using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.UI.Controls.Text.Rich;

namespace PulseOffice.Documents.UI.Canvas;

internal sealed class FolioTextOverlays(FolioEditor editor, FolioCanvasServices services)
{
    public Dictionary<string, List<(int From, int To)>> SelectionMap()
    {
        var map = new Dictionary<string, List<(int From, int To)>>(StringComparer.Ordinal);
        if (editor.Preedit is not null) return map;
        if (editor.BlockRanges.Count > 0)
        {
            foreach (var block in editor.BlockRanges)
            {
                if (!map.TryGetValue(block.Start.ParagraphId, out var spans)) map[block.Start.ParagraphId] = spans = [];
                spans.Add((block.Start.Offset, block.End.Offset));
            }
            return map;
        }
        if (!editor.HasSelection) return map;
        var range = editor.Selection;
        foreach (var paragraph in services.Order.Between(editor.Document, range.Start, range.End))
        {
            var from = paragraph.Id == range.Start.ParagraphId ? range.Start.Offset : 0;
            var to = paragraph.Id == range.End.ParagraphId ? range.End.Offset : paragraph.Length + 1;
            map[paragraph.Id] = [(from, to)];
        }
        return map;
    }

    public void PaintSelection(DrawingContext context, PageBox page, Dictionary<string, List<(int From, int To)>> selection, IBrush? accent)
    {
        if (selection.Count == 0) return;
        var brush = SelectionBrush(accent);
        var block = editor.BlockRanges.Count > 0;
        foreach (var line in page.AllLines)
        {
            if (!selection.TryGetValue(line.ParagraphId, out var spans)) continue;
            var composed = line.Line;
            foreach (var span in spans)
            {
                if (block && (span.From < composed.Start || span.To > composed.End)) continue;
                var from = Math.Max(span.From, composed.Start);
                var to = Math.Min(span.To, composed.End);
                var tail = span.To > composed.End && composed.IsLast;
                List<PulseOffice.Documents.Layout.Tree.GlyphRun> inlines = block ? [] : composed.Runs.Where(run => run is { SourceLength: 0, ObjectId: not null } && editor.Services.InlineObjects.Covers(run.SourceOffset, span.From, span.To)).ToList();
                if (to <= from && !tail && inlines.Count == 0) continue;
                using (Turn(context, page, line))
                {
                    foreach (var (left, right) in SelectedBands(line, from, to, tail))
                        context.FillRectangle(brush, new Rect(left, line.Top, Math.Max(1, right - left), composed.CaretHeight));
                    foreach (var inline in inlines)
                        context.FillRectangle(brush, new Rect(line.Left + inline.X, line.Top, Math.Max(1, inline.Width), composed.Height));
                }
            }
        }
    }

    public IReadOnlyList<(double Left, double Right)> SelectedBands(LineBox line, int from, int to, bool tail)
    {
        var bands = services.Geometry.BandsOf(line, from, to).ToList();
        if (!tail) return bands;

        var end = services.Geometry.XOf(line, Math.Max(from, to));
        var endsLeft = line.Line.Runs.LastOrDefault(run => run.SourceLength > 0) is { RightToLeft: true };
        var mark = endsLeft ? (Left: end - ParagraphMark, Right: end) : (Left: end, Right: end + ParagraphMark);
        var joined = bands.FindIndex(band => endsLeft ? Math.Abs(band.Left - end) < 0.5 : Math.Abs(band.Right - end) < 0.5);
        if (joined < 0) bands.Add(mark);
        else bands[joined] = (Math.Min(bands[joined].Left, mark.Left), Math.Max(bands[joined].Right, mark.Right));
        return bands;
    }

    private const double ParagraphMark = 4;

    public void PaintFound(DrawingContext context, PageBox page, IBrush? accent)
    {
        var found = services.Found.Of(editor);
        if (found.Count == 0) return;
        var fill = accent is ISolidColorBrush solid ? new SolidColorBrush(solid.Color, 0.16) : SelectionBrush(accent);
        var frame = new Pen(accent ?? fill, 0.75);
        foreach (var line in page.AllLines)
        {
            if (!found.TryGetValue(line.ParagraphId, out var spans)) continue;
            var composed = line.Line;
            foreach (var (start, end) in spans)
            {
                var from = Math.Max(start, composed.Start);
                var to = Math.Min(end, composed.End);
                if (to <= from) continue;
                using (Turn(context, page, line))
                {
                    foreach (var (left, right) in services.Geometry.BandsOf(line, from, to))
                    {
                        var box = new Rect(left, line.Top, Math.Max(1, right - left), composed.CaretHeight);
                        context.FillRectangle(fill, box);
                        context.DrawRectangle(null, frame, box);
                    }
                }
            }
        }
    }

    public Dictionary<string, IReadOnlyList<(int Start, int End)>> EditableMap() =>
        services.Exceptions is { } exceptions && editor.Document.Protection.Restriction is PulseOffice.Documents.Protection.DocumentRestriction.ReadOnly or PulseOffice.Documents.Protection.DocumentRestriction.Comments
            ? new(exceptions.Spans(editor.Document), StringComparer.Ordinal)
            : [];

    public void PaintEditable(DrawingContext context, PageBox page, Dictionary<string, IReadOnlyList<(int Start, int End)>> editable, IBrush? accent)
    {
        if (editable.Count == 0 || accent is not ISolidColorBrush solid) return;
        var fill = new SolidColorBrush(solid.Color, 0.1);
        var bracket = new Pen(accent, 1);
        foreach (var line in page.AllLines)
        {
            if (!editable.TryGetValue(line.ParagraphId, out var spans)) continue;
            var composed = line.Line;
            foreach (var (start, end) in spans)
            {
                var from = Math.Max(start, composed.Start);
                var to = Math.Min(end, composed.End);
                if (to <= from) continue;
                using (Turn(context, page, line))
                {
                    foreach (var (left, right) in services.Geometry.BandsOf(line, from, to))
                        context.FillRectangle(fill, new Rect(left, line.Top, Math.Max(1, right - left), composed.CaretHeight));
                    if (start >= composed.Start && start <= composed.End) Bracket(context, bracket, services.Geometry.XOf(line, start), line.Top, composed.CaretHeight, 1);
                    if (end >= composed.Start && end <= composed.End) Bracket(context, bracket, services.Geometry.XOf(line, end), line.Top, composed.CaretHeight, -1);
                }
            }
        }
    }

    private static void Bracket(DrawingContext context, Pen pen, double x, double top, double height, double direction)
    {
        context.DrawLine(pen, new Point(x, top), new Point(x, top + height));
        context.DrawLine(pen, new Point(x, top), new Point(x + 2 * direction, top));
        context.DrawLine(pen, new Point(x, top + height), new Point(x + 2 * direction, top + height));
    }

    public void PaintLayoutText(DrawingContext context, PageBox page, IBrush? accent)
    {
        var texts = editor.LayoutTexts.Where(text => text.Page == page.Index).ToList();
        if (texts.Count == 0) return;
        var brush = SelectionBrush(accent);
        foreach (var line in texts.SelectMany(text => text.Lines)) context.FillRectangle(brush, new Rect(line.X, line.Y, Math.Max(1, line.Width), line.Height));
    }

    public void PaintRegionCue(DrawingContext context, PageBox page, IBrush? accent)
    {
        var caret = editor.Caret.ParagraphId;
        var header = page.Header is { } top && top.Lines.Any(line => line.ParagraphId == caret) ? top : null;
        var footer = header is null && page.Footer is { } bottom && bottom.Lines.Any(line => line.ParagraphId == caret) ? bottom : null;
        if ((header ?? footer) is not { } area || accent is null) return;
        var line = new Pen(accent, 1, new DashStyle([4, 3], 0));
        var edge = header is not null ? area.Bounds.Y + area.Bounds.Height : area.Bounds.Y;
        var bodyTop = header is not null ? edge : page.Header is { } over ? over.Bounds.Y + over.Bounds.Height : 0;
        var bodyBottom = footer is not null ? edge : page.Footer is { } under ? under.Bounds.Y : page.Height;
        using (context.PushOpacity(0.45)) context.FillRectangle(OnAccentInk, new Rect(0, bodyTop, page.Width, Math.Max(0, bodyBottom - bodyTop)));
        context.DrawLine(line, new Point(0, edge), new Point(page.Width, edge));
        var region = services.Texts[header is not null ? "folio.region.header" : "folio.region.footer"];
        var label = new FormattedText(region, CultureInfo.CurrentCulture,
            ReadingDirection.Of(region), Typeface.Default, 9, OnAccentInk);
        var tag = new Rect(area.Bounds.X, header is not null ? edge : edge - label.Height - 4, label.Width + 10, label.Height + 4);
        context.FillRectangle(accent, tag, 2);
        context.DrawText(label, new Point(tag.X + 5, tag.Y + 2));
    }

    private static readonly IBrush OnAccentInk = new SolidColorBrush(Color.Parse(PulseOffice.UI.Theming.Palette.OnAccent));

    private IBrush SelectionBrush(IBrush? accent) => new SolidColorBrush(accent is ISolidColorBrush solid ? solid.Color : Colors.DodgerBlue, 0.28);

    public bool Covers(PulseOffice.Documents.Commenting.CommentAnchor anchor, PulseOffice.Documents.Editing.DocumentPosition caret)
    {
        var order = editor.Services.Order;
        return order.Contains(editor.Document, anchor.Start.ParagraphId) && order.Contains(editor.Document, anchor.End.ParagraphId)
            && order.Compare(editor.Document, anchor.Start, caret) <= 0 && order.Compare(editor.Document, caret, anchor.End) <= 0;
    }

    internal sealed record ControlRange(int From, int To, bool Active, bool First, string? Title);

    private sealed record ControlRangeKey(DocumentLayout Layout, long Revision, DocumentPosition Caret, bool Shade);

    private (ControlRangeKey Key, Dictionary<string, List<ControlRange>> Ranges)? _controls;

    public Dictionary<string, List<ControlRange>> ControlRanges(DocumentLayout layout, bool shade)
    {
        var key = new ControlRangeKey(layout, editor.Document.Revision, editor.Caret, shade);
        if (_controls is { } cached && cached.Key == key) return cached.Ranges;
        var ranges = CollectControlRanges(shade);
        _controls = (key, ranges);
        return ranges;
    }

    private Dictionary<string, List<ControlRange>> CollectControlRanges(bool shade)
    {
        var ranges = new Dictionary<string, List<ControlRange>>(StringComparer.Ordinal);
        var catalog = editor.Services.Controls.Catalog;
        var spans = catalog.All(editor.Document);
        if (spans.Count == 0) return ranges;
        var active = editor.ControlAt(editor.Caret)?.Id;
        foreach (var span in spans)
        {
            var current = span.Id == active;
            if (!shade && !current) continue;
            foreach (var paragraph in services.Order.Between(editor.Document, span.Start, span.End))
            {
                var from = paragraph.Id == span.Start.ParagraphId ? span.Start.Offset : 0;
                var to = paragraph.Id == span.End.ParagraphId ? span.End.Offset : paragraph.Length;
                if (!ranges.TryGetValue(paragraph.Id, out var list)) ranges[paragraph.Id] = list = [];
                list.Add(new ControlRange(from, to, current, paragraph.Id == span.Start.ParagraphId, span.Control.Title));
            }
        }
        return ranges;
    }

    public void PaintControls(DrawingContext context, PageBox page, Dictionary<string, List<ControlRange>> ranges, IBrush? brush)
    {
        if (ranges.Count == 0) return;
        var accent = brush is ISolidColorBrush solid ? solid.Color : Colors.DodgerBlue;
        var shade = new SolidColorBrush(accent, 0.08);
        var frame = new Pen(new SolidColorBrush(accent, 0.75), 0.75);
        var titled = new HashSet<string>(StringComparer.Ordinal);
        foreach (var line in page.AllLines)
        {
            if (!ranges.TryGetValue(line.ParagraphId, out var list)) continue;
            var composed = line.Line;
            foreach (var range in list)
            {
                var from = Math.Max(range.From, composed.Start);
                var to = Math.Min(range.To, composed.End);
                if (to < from || to == from && range.To > range.From) continue;
                var bands = services.Geometry.BandsOf(line, from, to);
                var left = (bands.Count > 0 ? bands[0].Left : services.Geometry.XOf(line, from)) - 1;
                var right = Math.Max(left + 4, (bands.Count > 0 ? bands[^1].Right : left + 1) + 1);
                var box = new Rect(left, line.Top, right - left, composed.CaretHeight);
                context.FillRectangle(shade, box);
                if (!range.Active) continue;
                context.DrawRectangle(null, frame, box, 1.5, 1.5);
                if (!range.First || range.Title is not { Length: > 0 } title || !titled.Add(line.ParagraphId)) continue;
                var label = new FormattedText(title, System.Globalization.CultureInfo.CurrentUICulture, ReadingDirection.Of(title), Typeface.Default, 7.5, Brushes.White);
                var tab = new Rect(left, line.Top - label.Height - 2, label.Width + 6, label.Height + 2);
                context.FillRectangle(new SolidColorBrush(accent, 0.9), tab, 1.5f);
                context.DrawText(label, new Point(tab.X + 3, tab.Y + 1));
            }
        }
    }

    public void PaintCommentRanges(DrawingContext context, PageBox page, CommentSheet sheet)
    {
        if (sheet.Ranges.Count == 0) return;
        foreach (var line in page.AllLines)
        {
            if (!sheet.Ranges.TryGetValue(line.ParagraphId, out var ranges)) continue;
            var composed = line.Line;
            foreach (var range in ranges)
            {
                var from = Math.Max(range.From, composed.Start);
                var to = Math.Min(range.To, composed.End);
                if (to <= from) continue;
                foreach (var (left, right) in services.Geometry.BandsOf(line, from, to))
                    context.FillRectangle(new SolidColorBrush(Color.FromUInt32(range.Color), range.Resolved ? 0.08 : 0.18), new Rect(left, line.Top, Math.Max(1, right - left), composed.CaretHeight));
            }
        }
    }

    public void PaintWaves(DrawingContext context, PageBox page)
    {
        if (!services.Proofing.Enabled) return;
        var covers = page.AllObjects.Where(Hides).ToList();
        foreach (var group in page.AllLines.GroupBy(line => line.ParagraphId))
        {
            if (editor.Preedit is not null && group.Key == editor.PreeditAt.ParagraphId) continue;
            if (editor.ContentOf(group.Key) is not { } paragraph) continue;
            foreach (var mark in services.Proofing.Marks(editor.Document, group.Key, paragraph))
            {
                foreach (var line in group)
                {
                    var from = Math.Max(mark.Start, Math.Max(line.Line.Start, line.Line.DropCapEnd));
                    var to = Math.Min(mark.Start + mark.Length, line.Line.End);
                    if (to <= from) continue;
                    using (Turn(context, page, line))
                    {
                        foreach (var (left, right) in Uncovered(services.Geometry.BandsOf(line, from, to), covers, line))
                            services.Waves.PaintWave(context, new Rect(left, line.Top, right - left, line.Line.CaretHeight), 0.05, mark.Grammar);
                    }
                }
            }
        }
    }

    private bool Hides(ObjectBox box) => box.Layer is ObjectLayer.Front or ObjectLayer.Wrapped && editor.Document.Objects.Find(box.ObjectId)?.Content switch
    {
        PulseOffice.Documents.Objects.EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject shape } => shape.Shape != PulseOffice.Drawing.Shapes.ShapeKind.Line && shape.Style.Fill.IsVisible,
        PulseOffice.Documents.Objects.EmbeddedContent { Value: PulseOffice.Drawing.Freeform.FreeformObject freeform } => freeform.Style.Fill.IsVisible,
        PulseOffice.Documents.Objects.EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ConnectorObject or PulseOffice.Drawing.Shapes.ShapeGroupObject } => false,
        PulseOffice.Documents.Objects.EmbeddedContent => true,
        _ => box.Content.OfType<DecorationBox>().Any(decoration => decoration.Kind == DecorationKind.FrameBackground),
    };

    private IEnumerable<(double Left, double Right)> Uncovered(IEnumerable<(double Left, double Right)> bands, IReadOnlyList<ObjectBox> covers, LineBox line)
    {
        var height = line.Top + line.Line.CaretHeight;
        foreach (var cover in covers.Where(cover => cover.RotatedBounds.Y < height && cover.RotatedBounds.Bottom > height && !cover.Lines.Contains(line)))
        {
            var bounds = cover.RotatedBounds;
            bands = [.. bands.SelectMany(band => new[] { (band.Left, Right: Math.Min(band.Right, bounds.X)), (Left: Math.Max(band.Left, bounds.Right), band.Right) }).Where(band => band.Right > band.Left)];
        }
        return bands;
    }

    public void PaintCells(DrawingContext context, PageBox page, PulseOffice.Documents.Editing.Tables.TableSelection cells, IBrush? accent)
    {
        var brush = new SolidColorBrush(accent is ISolidColorBrush solid ? solid.Color : Colors.DodgerBlue, 0.22);
        foreach (var table in page.Tables.Where(table => table.TableId == cells.Table.Id))
            foreach (var cell in table.Cells.Where(cell => cells.Range.Contains(cell.Row, cell.Column)))
                context.FillRectangle(brush, new Rect(cell.Bounds.X, cell.Bounds.Y, cell.Bounds.Width, cell.Bounds.Height));
    }

    private double FirstLine(double start, double step, double visibleTop) =>
        visibleTop <= start ? start : start + Math.Floor((visibleTop - start) / step) * step;

    public void PaintGrids(DrawingContext context, PageBox page, double visibleTop, double visibleBottom, double scale, IBrush? accent, PulseOffice.Drawing.Shapes.ObjectBox? helpline)
    {
        var view = services.ViewLayout;
        var content = page.Content;
        var last = Math.Min(content.Bottom, visibleBottom);
        if (view.Grid)
        {
            var dot = new SolidColorBrush(Color.FromArgb(150, 100, 116, 139));
            var size = 1.2 / scale;
            var dots = new StreamGeometry();
            using (var pen = dots.Open())
            {
                for (var y = FirstLine(content.Y, view.GridSpacing, visibleTop); y <= last + 0.01; y += view.GridSpacing)
                    for (var x = content.X; x <= content.Right + 0.01; x += view.GridSpacing)
                    {
                        pen.BeginFigure(new Point(x - size / 2, y - size / 2), true);
                        pen.LineTo(new Point(x + size / 2, y - size / 2));
                        pen.LineTo(new Point(x + size / 2, y + size / 2));
                        pen.LineTo(new Point(x - size / 2, y + size / 2));
                        pen.EndFigure(true);
                    }
            }
            context.DrawGeometry(dot, null, dots);
        }
        if (view.BaselineGrid)
        {
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(90, 37, 99, 235)), 0.5 / scale);
            var spacing = Math.Max(6, (editor.Document.Styles.DefaultCharacter.FontSize ?? 12) * 1.17);
            for (var y = FirstLine(content.Y + spacing, spacing, visibleTop); y <= last; y += spacing)
                context.DrawLine(pen, new Point(content.X, y), new Point(content.Right, y));
        }
        if (view.Helplines && helpline is { } area)
        {
            var pen = new Pen(accent ?? Brushes.DodgerBlue, 0.6 / scale, new DashStyle([4, 3], 0));
            foreach (var x in new[] { area.X, area.X + area.Width })
                context.DrawLine(pen, new Point(x, 0), new Point(x, page.Height));
            foreach (var y in new[] { area.Y, area.Y + area.Height })
                context.DrawLine(pen, new Point(0, y), new Point(page.Width, y));
        }
    }

    private DrawingContext.PushedState? Turn(DrawingContext context, PageBox page, LineBox line) =>
        page.TurnsOf(candidate => ReferenceEquals(candidate, line)) is { Count: > 0 } turns
            ? context.PushTransform(turns.Reverse().Aggregate(Matrix.Identity, (matrix, owner) => matrix * new ObjectTransform(owner.RotationDegrees).Around(new Rect(owner.Bounds.X, owner.Bounds.Y, owner.Bounds.Width, owner.Bounds.Height))))
            : null;
}
