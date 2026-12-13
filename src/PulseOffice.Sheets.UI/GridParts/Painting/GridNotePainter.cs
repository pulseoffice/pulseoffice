using Avalonia;
using Avalonia.Media;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets.Addressing;
using PulseOffice.UI.Theming;

namespace PulseOffice.Sheets.UI.GridParts.Painting;

internal sealed class GridNotePainter(GridViewport viewport, IGridTheme theme, GridDisplayOptions options, IInterfaceFont font)
{
    private const double Padding = 4;
    private const double TextSize = 11;
    private const double MarkSize = 6;

    public Rect NoteBounds(CellAddress address, CellComment comment)
    {
        var cell = viewport.MergedRect(address);
        var box = options.NotePreview is { } preview && preview.Address == address ? preview.Box : comment.Box ?? CommentBox.Default;
        return new Rect(
            cell.Right + GridGeometry.ToPixels(Twip.FromPoints(box.OffsetX)),
            Math.Max(cell.Y + GridGeometry.ToPixels(Twip.FromPoints(box.OffsetY)), viewport.Geometry.ColumnHeaderHeight),
            GridGeometry.ToPixels(Twip.FromPoints(box.Width)),
            GridGeometry.ToPixels(Twip.FromPoints(box.Height)));
    }

    public (CellAddress Address, CommentBox? Stored, CommentBox Box, Rect Bounds)? NoteAt(Point point)
    {
        if (viewport.Sheet is not { } sheet || sheet.Comments.Count == 0 || !viewport.GridArea().Contains(point)) return null;

        foreach (var (address, comment) in sheet.Comments.Reverse())
        {
            if (!comment.IsAlwaysVisible) continue;
            var bounds = NoteBounds(address, comment);
            if (bounds.Contains(point)) return (address, comment.Box, comment.Box ?? CommentBox.Default, bounds);
        }

        return null;
    }

    public void PaintNotes(DrawingContext context)
    {
        if (viewport.Sheet is not { } sheet || sheet.Comments.Count == 0) return;

        var area = viewport.GridArea();
        var fill = theme.Brush(Palette.Keys.SurfaceOverlay, Brushes.LightYellow);
        var ink = theme.Brush(Palette.Keys.TextPrimary, Brushes.Black);
        var border = new Pen(theme.Brush(Palette.Keys.BorderStrong, Brushes.Gray), 1);

        foreach (var (address, comment) in sheet.Comments)
        {
            if (!comment.IsAlwaysVisible) continue;
            var bounds = NoteBounds(address, comment);
            if (!bounds.Intersects(area)) continue;

            var cell = viewport.MergedRect(address);
            context.DrawLine(border, new Point(cell.Right, cell.Y), new Point(bounds.X, bounds.Y + Math.Min(bounds.Height, 10)));
            context.FillRectangle(fill, bounds);
            context.DrawRectangle(border, bounds);

            var body = Text(comment);
            var width = Math.Max(bounds.Width - 2 * Padding, 1);
            var text = Lay(body, width, ink);
            var lines = WholeLines(bounds.Height, ink);
            var continues = text.Height > LineHeight(ink) * lines + 1;
            if (continues) text.MaxLineCount = lines;

            using (context.PushClip(bounds))
            {
                viewport.DrawText(context, text, new Point(bounds.X + Padding, bounds.Y + Padding));
                if (continues) DrawContinuation(context, bounds, ink);
            }
        }
    }

    public int WholeLines(double height, IBrush ink) =>
        Math.Max(1, (int)((height - 2 * Padding + 1) / LineHeight(ink)));

    private double LineHeight(IBrush ink) => Lay("Ag", double.PositiveInfinity, ink).Height;

    private FormattedText Lay(string text, double width, IBrush ink)
    {
        var formatted = new FormattedText(
            text, System.Globalization.CultureInfo.CurrentCulture, FlowDirection.LeftToRight, new Typeface(font.Family), TextSize, ink);
        if (!double.IsInfinity(width)) formatted.MaxTextWidth = width;
        return formatted;
    }

    private void DrawContinuation(DrawingContext context, Rect bounds, IBrush ink)
    {
        var mark = new StreamGeometry();
        using (var draw = mark.Open())
        {
            draw.BeginFigure(new Point(bounds.Right - MarkSize * 2, bounds.Bottom - MarkSize - 1), true);
            draw.LineTo(new Point(bounds.Right - MarkSize, bounds.Bottom - MarkSize - 1));
            draw.LineTo(new Point(bounds.Right - MarkSize * 1.5, bounds.Bottom - 3));
            draw.EndFigure(true);
        }

        context.DrawGeometry(theme.Brush(Palette.Keys.TextSecondary, ink), null, mark);
    }

    private string Text(CellComment comment) =>
        string.Join("\n", new[] { Line(comment.Author, comment.Text) }.Concat(comment.Replies.Select(reply => Line(reply.Author, reply.Text))));

    private string Line(string? author, string text) => author is { Length: > 0 } ? $"{author}: {text}" : text;
}
