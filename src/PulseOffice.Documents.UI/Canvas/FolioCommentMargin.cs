using PulseOffice.UI.Controls.Text.Rich;
using System.Globalization;
using Avalonia;
using Avalonia.Media;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Commenting;
using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Revisions;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.UI.Theming;

namespace PulseOffice.Documents.UI.Canvas;

public sealed record CommentBalloon(CommentAnchor Anchor, Rect Bounds, Point Origin, Color Ink, FormattedText Header, FormattedText Body);

public sealed record CommentFinds(
    TextDocument Document,
    IReadOnlyDictionary<string, IReadOnlyList<PulseOffice.Documents.UI.Editing.CommentFind>> All,
    PulseOffice.Documents.Editing.SearchMatch? Focused,
    IBrush? Accent);

public sealed record CommentInks(Color Surface, Color Sunken, IBrush Text);

public sealed record CommentRange(int From, int To, uint Color, bool Resolved);

public sealed record CommentSheet(IReadOnlyList<CommentAnchor> Anchors, IReadOnlyDictionary<string, uint> Colors)
{
    public IReadOnlyDictionary<string, IReadOnlyList<CommentRange>> Ranges { get; init; } = new Dictionary<string, IReadOnlyList<CommentRange>>();
}

public interface IFolioCommentMargin
{
    double Width { get; }

    bool Shows(TextDocument document);

    CommentSheet Sheet(TextDocument document);

    Color HeaderInk(Color author, Color surface);

    (Color Back, Color Header) Look(Color author, bool faded, CommentInks inks);

    IReadOnlyList<CommentBalloon> Place(TextDocument document, CommentSheet sheet, PageBox page, string? current = null);

    void Paint(DrawingContext context, PageBox page, IReadOnlyList<CommentBalloon> balloons, string? current, double scale, CommentInks inks, CommentFinds? finds = null);
}

public sealed class FolioCommentMargin(ICommentAnchors anchors, IAuthorColors colors, IFolioViewMarks marks, ILineOffsets geometry, PulseOffice.Documents.UI.Editing.IParagraphOrder order, IColorContrast contrast, IInterfaceFont font, PulseOffice.UI.Controls.Fonts.IDisplayFonts? display = null) : IFolioCommentMargin
{
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<PageBox, Tuple<CommentSheet, string?, IReadOnlyList<CommentBalloon>>> _placed = new();

    private const double Gutter = 10;
    private const double Padding = 6;
    private const double Spacing = 6;
    private const int BodyLines = 24;
    private const int CrowdedBodyLines = 6;
    private const double TextContrast = 4.5;

    public double Width => 190;

    public bool Shows(TextDocument document) => marks.Comments && document.Comments.All.Any(comment => marks.ResolvedComments || !comment.Resolved);

    private (TextDocument? Document, long Revision, bool Resolved, CommentSheet? Sheet) _cached;

    public CommentSheet Sheet(TextDocument document)
    {
        if (ReferenceEquals(_cached.Document, document) && _cached.Revision == document.Revision && _cached.Resolved == marks.ResolvedComments && _cached.Sheet is { } sheet) return sheet;
        var shown = anchors.All(document).Where(anchor => marks.ResolvedComments || !anchor.Comment.Resolved).ToList();
        var palette = colors.Of(document);
        var built = new CommentSheet(shown, palette) { Ranges = Ranges(document, shown, palette) };
        _cached = (document, document.Revision, marks.ResolvedComments, built);
        return built;
    }

    private Dictionary<string, IReadOnlyList<CommentRange>> Ranges(TextDocument document, IReadOnlyList<CommentAnchor> shown, IReadOnlyDictionary<string, uint> palette)
    {
        var ranges = new Dictionary<string, List<CommentRange>>(StringComparer.Ordinal);
        foreach (var anchor in shown.Where(anchor => anchor.Start != anchor.End))
        {
            var color = palette.TryGetValue(anchor.Comment.Author, out var found) ? found : 0xFF808080;
            if (anchor.Start.ParagraphId == anchor.End.ParagraphId)
            {
                Add(ranges, anchor.Start.ParagraphId, new CommentRange(anchor.Start.Offset, anchor.End.Offset, color, anchor.Comment.Resolved));
                continue;
            }
            if (!order.Contains(document, anchor.Start.ParagraphId) || !order.Contains(document, anchor.End.ParagraphId)) continue;
            foreach (var paragraph in order.Between(document, anchor.Start, anchor.End))
            {
                var from = paragraph.Id == anchor.Start.ParagraphId ? anchor.Start.Offset : 0;
                var to = paragraph.Id == anchor.End.ParagraphId ? anchor.End.Offset : paragraph.Length;
                Add(ranges, paragraph.Id, new CommentRange(from, to, color, anchor.Comment.Resolved));
            }
        }
        return ranges.ToDictionary(pair => pair.Key, pair => (IReadOnlyList<CommentRange>)pair.Value, StringComparer.Ordinal);
    }

    private void Add(Dictionary<string, List<CommentRange>> ranges, string paragraphId, CommentRange range)
    {
        if (!ranges.TryGetValue(paragraphId, out var list)) ranges[paragraphId] = list = [];
        list.Add(range);
    }

    public IReadOnlyList<CommentBalloon> Place(TextDocument document, CommentSheet sheet, PageBox page, string? current = null)
    {
        if (_placed.TryGetValue(page, out var cached) && ReferenceEquals(cached.Item1, sheet) && cached.Item2 == current) return cached.Item3;
        var balloons = Compute(document, sheet, page, _ => BodyLines);
        if (balloons.Count > 0 && balloons[^1].Bounds.Bottom > page.Height)
            balloons = Compute(document, sheet, page, comment => comment.Id == current ? BodyLines : CrowdedBodyLines);
        _placed.AddOrUpdate(page, Tuple.Create(sheet, current, balloons));
        return balloons;
    }

    private IReadOnlyList<CommentBalloon> Compute(TextDocument document, CommentSheet sheet, PageBox page, Func<Comment, int> bodyLines)
    {
        var typeface = new Typeface(font.Family);
        var bold = new Typeface(font.Family, FontStyle.Normal, FontWeight.SemiBold);
        var lines = page.AllLines.ToLookup(line => line.ParagraphId, StringComparer.Ordinal);
        var placed = new List<(CommentAnchor Anchor, Point Origin)>();
        foreach (var anchor in sheet.Anchors)
        {
            if (!lines.Contains(anchor.Start.ParagraphId)) continue;
            var line = lines[anchor.Start.ParagraphId].FirstOrDefault(candidate =>
                anchor.Start.Offset >= candidate.Line.Start && (anchor.Start.Offset < candidate.Line.End || candidate.Line.IsLast));
            if (line is null) continue;
            placed.Add((anchor, new Point(geometry.XOf(line, anchor.Start.Offset), line.Top + line.Line.Height)));
        }
        var result = new List<CommentBalloon>();
        var bottom = 0.0;
        var width = Width - Gutter * 2;
        foreach (var (anchor, origin) in placed.OrderBy(item => item.Origin.Y).ThenBy(item => item.Origin.X))
        {
            var ink = Color.FromUInt32(sheet.Colors.TryGetValue(anchor.Comment.Author, out var found) ? found : 0xFF808080);
            var header = Text(Header(anchor.Comment, document), bold, 7.5, ink, width - Padding * 2, 1);
            var lead = Lead(anchor.Comment);
            var body = Text(Body(document, anchor.Comment), lead?.Font is { Length: > 0 } family ? new Typeface(display?.Resolve(family) ?? new FontFamily(family)) : typeface, lead?.FontSize ?? 8, Color.FromRgb(0x22, 0x22, 0x22), width - Padding * 2, bodyLines(anchor.Comment));
            var height = header.Height + body.Height + Padding * 2 + 2;
            var top = Math.Max(origin.Y - 12, bottom + Spacing);
            var bounds = new Rect(page.Width + Gutter, top, width, height);
            result.Add(new CommentBalloon(anchor, bounds, origin, ink, header, body));
            bottom = bounds.Bottom;
        }
        return result;
    }

    public void Paint(DrawingContext context, PageBox page, IReadOnlyList<CommentBalloon> balloons, string? current, double scale, CommentInks inks, CommentFinds? finds = null)
    {
        foreach (var balloon in balloons)
        {
            var chosen = balloon.Anchor.Comment.Id == current;
            var faded = balloon.Anchor.Comment.Resolved && !chosen;
            var (back, ink) = Look(balloon.Ink, faded, inks);
            var stroke = new SolidColorBrush(ink, faded ? 0.5 : 1);
            var pen = new Pen(stroke, (chosen ? 1.6 : 0.8) / Math.Max(0.1, scale)) { DashStyle = chosen ? null : DashStyle.Dash };
            var elbow = new Point(page.Width, balloon.Origin.Y);
            context.DrawLine(pen, balloon.Origin, elbow);
            context.DrawLine(pen, elbow, new Point(balloon.Bounds.X, balloon.Bounds.Y + 8));
            var fill = new SolidColorBrush(back);
            context.DrawRectangle(fill, new Pen(stroke, (chosen ? 1.6 : 0.8) / Math.Max(0.1, scale)), new RoundedRect(balloon.Bounds, 4));
            context.DrawRectangle(stroke, null, new Rect(balloon.Bounds.X, balloon.Bounds.Y, 3, balloon.Bounds.Height));
            balloon.Header.SetForegroundBrush(new SolidColorBrush(ink));
            context.DrawText(balloon.Header, new Point(balloon.Bounds.X + Padding, balloon.Bounds.Y + Padding));
            using var opacity = context.PushOpacity(faded ? 0.8 : 1);
            var bodyOrigin = new Point(balloon.Bounds.X + Padding, balloon.Bounds.Y + Padding + balloon.Header.Height + 2);
            if (finds is not null) PaintFinds(context, balloon, bodyOrigin, finds);
            balloon.Body.SetForegroundBrush(inks.Text);
            context.DrawText(balloon.Body, bodyOrigin);
        }
    }

    private void PaintFinds(DrawingContext context, CommentBalloon balloon, Point origin, CommentFinds finds)
    {
        if (finds.Accent is not ISolidColorBrush accent) return;
        var document = finds.Document;
        var fill = new SolidColorBrush(accent.Color, 0.22);
        var focus = new SolidColorBrush(accent.Color, 0.5);
        var starts = BodyStarts(document, balloon.Anchor.Comment, out var length);
        void Mark(string paragraphId, int from, int to, IBrush brush)
        {
            if (!starts.TryGetValue(paragraphId, out var at)) return;
            var start = Math.Clamp(at.Start + from, 0, length);
            var end = Math.Clamp(at.Start + Math.Min(to, at.Length), start, length);
            if (end <= start) return;
            if (balloon.Body.SafeHighlight(origin, start, end - start) is { } area) context.DrawGeometry(brush, null, area);
        }
        foreach (var comment in document.Comments.Thread(balloon.Anchor.Comment.Id))
            if (finds.All.TryGetValue(comment.Id, out var found))
                foreach (var item in found) Mark(item.ParagraphId, item.From, item.To, fill);
        if (finds.Focused is { CommentId: { } focusedId } focused && starts.ContainsKey(focused.Range.Start.ParagraphId)
            && document.Comments.Thread(balloon.Anchor.Comment.Id).Any(comment => comment.Id == focusedId))
        {
            var end = focused.Range.End.ParagraphId == focused.Range.Start.ParagraphId ? focused.Range.End.Offset : int.MaxValue;
            Mark(focused.Range.Start.ParagraphId, focused.Range.Start.Offset, end, focus);
        }
    }

    private Dictionary<string, (int Start, int Length)> BodyStarts(TextDocument document, Comment root, out int length)
    {
        var starts = new Dictionary<string, (int Start, int Length)>(StringComparer.Ordinal);
        var position = 0;
        var first = true;
        foreach (var comment in document.Comments.Thread(root.Id))
        {
            if (!first) position += 1 + ("↳ " + comment.Author + ": ").Length;
            first = false;
            var paragraphs = comment.Content.Blocks.OfType<ParagraphBlock>().ToList();
            for (var index = 0; index < paragraphs.Count; index++)
            {
                starts[paragraphs[index].Id] = (position, paragraphs[index].Text.Length);
                position += paragraphs[index].Text.Length + (index < paragraphs.Count - 1 ? 1 : 0);
            }
        }
        length = position;
        return starts;
    }

    public (Color Back, Color Header) Look(Color author, bool faded, CommentInks inks)
    {
        ArgumentNullException.ThrowIfNull(inks);
        var back = faded ? inks.Sunken : Color.FromArgb(255, Blend(author.R, inks.Surface.R), Blend(author.G, inks.Surface.G), Blend(author.B, inks.Surface.B));
        return (back, HeaderInk(author, back));
    }

    public Color HeaderInk(Color author, Color surface) => contrast.Readable(author, [surface], TextContrast);

    private byte Blend(byte channel, byte surface) => (byte)(channel + (surface - channel) * 0.88);

    private FormattedText Text(string text, Typeface typeface, double size, Color color, double width, int lines) =>
        new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, typeface, size, new SolidColorBrush(color))
        {
            MaxTextWidth = Math.Max(20, width),
            MaxLineCount = lines,
            Trimming = TextTrimming.CharacterEllipsis,
        };

    private string Header(Comment comment, TextDocument document)
    {
        var date = comment.Date == default ? string.Empty : "  " + comment.Date.LocalDateTime.ToString("g", CultureInfo.CurrentCulture);
        var replies = document.Comments.Thread(comment.Id).Count() - 1;
        return (comment.Resolved ? "✓ " : string.Empty) + comment.Author + date + (replies > 0 ? "  ↳" + replies.ToString(CultureInfo.CurrentCulture) : string.Empty);
    }

    private string Body(TextDocument document, Comment root)
    {
        var parts = new List<string> { Plain(root) };
        parts.AddRange(document.Comments.Thread(root.Id).Skip(1).Select(reply => "↳ " + reply.Author + ": " + Plain(reply)));
        return string.Join("\n", parts);
    }

    private static PulseOffice.Text.Rich.TextRun? Lead(Comment comment) =>
        comment.Content.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Content.Runs).FirstOrDefault();

    private string Plain(Comment comment) => string.Join(" ", comment.Content.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text));
}
