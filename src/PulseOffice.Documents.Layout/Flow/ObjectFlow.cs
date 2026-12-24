using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;

namespace PulseOffice.Documents.Layout.Flow;

internal sealed record Obstacle(WrapObstacle Shape, LayoutRect Area)
{
    public LayoutRect Rect => Shape.Rect;

    public WrapMode Mode => Shape.Mode;

    public string? OnlyParagraph { get; init; }

    public Obstacle For(string paragraphId) => OnlyParagraph is { } only && only != paragraphId && Mode != WrapMode.Through ? this with { Shape = Shape with { Mode = WrapMode.None, Outline = null } } : this;
}

internal sealed class ObjectFlow(PaginationRun pagination, PaginationRequest request, IObjectPlacement placement, IStoryComposer stories, IObjectOutlines outlines)
{
    private readonly List<ObjectBox> _objects = [];
    private readonly List<Obstacle> _obstacles = [];
    private readonly HashSet<string> _placedObjects = new(StringComparer.Ordinal);

    public IReadOnlyList<ObjectBox> Boxes => _objects;

    public IEnumerable<Obstacle> Blocking(IReadOnlyList<Obstacle> candidates, string paragraphId) =>
        _obstacles.Concat(candidates.Where(Blocks)).Where(Blocks).Select(obstacle => obstacle.For(paragraphId));

    public void OpenPage(int number)
    {
        _obstacles.Clear();
        var geometry = pagination.Geometry;
        foreach (var item in request.PageObjects(number))
        {
            AddObject(item, placement.Place(item, new ObjectFrame(geometry, geometry.Body.X, geometry.Body.Width, geometry.Body.Y) { EvenPage = pagination.EvenPage }));
        }
    }

    public void Clear()
    {
        _objects.Clear();
        _placedObjects.Clear();
    }

    public bool HeightDependent(ParagraphEntry entry) =>
        entry.AnchoredObjects.Any(id => !_placedObjects.Contains(id) && request.Object(id) is { } item
            && item.Placement.Vertical is VerticalRelation.Paragraph or VerticalRelation.ParagraphArea
            && item.Placement.VerticalAlign is ObjectAlignment.Center or ObjectAlignment.End or ObjectAlignment.Outside);

    public IReadOnlyList<Obstacle> Candidates(ParagraphEntry entry, double top, double? wrappedHeight = null)
    {
        var result = new List<Obstacle>();
        ObjectFrame? frame = null;
        foreach (var id in entry.AnchoredObjects)
        {
            if (_placedObjects.Contains(id) || request.Object(id) is not { } item) continue;
            frame ??= Frame(entry, top, wrappedHeight);
            var rect = Grown(item, placement.Place(item, frame));
            var turned = RotatedRect.Around(rect, item.RotationDegrees);
            result.Add(Obstacle(item, rect, turned));
        }
        return result;
    }

    private ObjectFrame Frame(ParagraphEntry entry, double top, double? wrappedHeight)
    {
        var lines = entry.Lines(pagination.ColumnWidth);
        return new ObjectFrame(pagination.Geometry, pagination.ColumnLeft, pagination.ColumnWidth, top)
        {
            ParagraphHeight = wrappedHeight ?? lines.Sum(line => line.Height),
            LineHeight = lines.Count > 0 ? lines[0].Height : double.NaN,
            EvenPage = pagination.EvenPage,
        };
    }

    public bool Wrapped(IReadOnlyList<Obstacle> candidates)
    {
        var left = pagination.ColumnLeft;
        var band = new LayoutRect(left, pagination.Y, pagination.ColumnWidth, Math.Max(0, pagination.Bottom - pagination.Y));
        return _obstacles.Concat(candidates).Any(obstacle => Blocks(obstacle) && obstacle.Rect.Intersects(band));
    }

    public double Below(double left, double width, double top, double height)
    {
        var y = top;
        var moved = true;
        while (moved)
        {
            moved = false;
            foreach (var obstacle in _obstacles.Where(Blocks))
            {
                var rect = obstacle.Rect;
                if (rect.Right <= left || rect.X >= left + width || rect.Bottom <= y || rect.Y >= y + height) continue;
                y = rect.Bottom;
                moved = true;
            }
        }
        return y;
    }

    private Obstacle Obstacle(AnchoredObject item, LayoutRect rect, LayoutRect turned) =>
        new(new WrapObstacle(Spaced(turned, item), item.Wrap) { Outline = outlines.Outline(item, rect), Spread = item.WrapSpacing }, rect)
        {
            OnlyParagraph = item.WrapFirstParagraph && item.Anchor.Accept(new AnchorParagraph()) is { } paragraph ? paragraph : null,
        };

    private bool Blocks(Obstacle obstacle) => obstacle.Mode != WrapMode.Through;

    public void Commit(ParagraphEntry entry, IReadOnlyList<Obstacle> candidates)
    {
        if (candidates.Count == 0) return;
        var index = 0;
        foreach (var id in entry.AnchoredObjects)
        {
            if (_placedObjects.Contains(id) || request.Object(id) is not { } item) continue;
            var obstacle = candidates[index++];
            AddObject(item, obstacle.Area);
        }
    }

    private void AddObject(AnchoredObject item, LayoutRect rect)
    {
        _placedObjects.Add(item.Id);
        var layer = item.InBackground ? ObjectLayer.Behind : item.Wrap == WrapMode.Through ? ObjectLayer.Front : ObjectLayer.Wrapped;
        rect = Grown(item, rect);
        var content = (IReadOnlyList<LayoutBox>)[.. Decorations(item.Id, rect), .. FrameContent(item.Id, rect)];
        _objects.Add(new ObjectBox(item.Id, rect, layer) { Content = content, RotationDegrees = item.RotationDegrees, FlipHorizontal = item.FlipHorizontal, FlipVertical = item.FlipVertical, ZOrder = item.ZOrder });
        foreach (var line in content.OfType<LineBox>().Concat(content.OfType<TableBox>().SelectMany(table => table.Lines))) Inline(line);
        if (request.Frame(item.Id) is { } frame)
            foreach (var note in frame.Atoms.SelectMany(atom => atom.Notes).Distinct()) pagination.Footnotes.Reserve(note, pagination.Y);
        var turned = RotatedRect.Around(rect, item.RotationDegrees);
        if (layer == ObjectLayer.Wrapped) _obstacles.Add(Obstacle(item, rect, turned));
    }

    private IEnumerable<LayoutBox> Decorations(string id, LayoutRect rect)
    {
        if (request.FrameLook(id) is not { } look) yield break;
        if (look.Background is { } fill && fill >> 24 != 0) yield return new DecorationBox(DecorationKind.FrameBackground, rect, fill, 0) { Owner = id };
        if (look.BorderWidth is > 0 and var width) yield return new DecorationBox(DecorationKind.FrameBorder, rect, look.BorderColor, width) { Owner = id };
    }

    private bool Resizes(AnchoredObject item) =>
        item.Content is EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject { Style.Text.Autofit: PulseOffice.Text.Rich.TextAutofit.ResizeShape } } && request.Frame(item.Id) is { Atoms.Count: > 0 };

    private LayoutRect Grown(AnchoredObject item, LayoutRect rect)
    {
        if (request.Frame(item.Id) is not { } frame) return rect;
        var height = frame.Height + 2 * request.FrameInset(item.Id);
        if (item.Content is EmbeddedContent { Value: PulseOffice.Drawing.Shapes.ShapeObject { Style.Text.Autofit: PulseOffice.Text.Rich.TextAutofit.ResizeShape } } && frame.Atoms.Count > 0)
        {
            var margins = request.FrameMargins(item.Id, rect.Width, rect.Height);
            if (request.FrameTurn(item.Id) != 0)
            {
                var across = rect.Width > 0 ? Math.Clamp(margins.Width(rect.Width) / rect.Width, 0.05, 1) : 1;
                return rect with { Width = Math.Max(1, height / across) };
            }
            var share = rect.Height > 0 ? Math.Clamp(margins.Height(rect.Height) / rect.Height, 0.05, 1) : 1;
            return rect with { Height = Math.Max(1, height / share) };
        }
        return rect.Height < height ? rect with { Height = height } : rect;
    }

    private LayoutRect Spaced(LayoutRect rect, AnchoredObject item)
    {
        var spacing = item.WrapSpacing;
        return new LayoutRect(
            rect.X - spacing.Left.ToPoints(),
            rect.Y - spacing.Top.ToPoints(),
            rect.Width + spacing.Left.ToPoints() + spacing.Right.ToPoints(),
            rect.Height + spacing.Top.ToPoints() + spacing.Bottom.ToPoints());
    }

    private IReadOnlyList<LayoutBox> FrameContent(string id, LayoutRect rect)
    {
        if (request.Frame(id) is { } frame)
        {
            var inner = Inner(rect, request.FrameMargins(id, rect.Width, rect.Height));
            if (request.FrameTurn(id) is not 0 and var degrees)
            {
                var lying = new LayoutRect(inner.X + (inner.Width - inner.Height) / 2, inner.Y + (inner.Height - inner.Width) / 2, inner.Height, inner.Width);
                return [new TurnedBox(lying, degrees, StoryIn(frame, lying, request.FrameInset(id), request.FrameAlignment(id), id))];
            }
            return StoryIn(frame, inner, request.FrameInset(id), request.FrameAlignment(id), id);
        }
        return [.. request.MemberFrames(id).SelectMany(member => MemberContent(member, rect, id))];
    }

    private IEnumerable<LayoutBox> MemberContent(MemberFrame member, LayoutRect rect, string id)
    {
        var box = new LayoutRect(rect.X + member.X * rect.Width, rect.Y + member.Y * rect.Height, member.Width * rect.Width, member.Height * rect.Height);
        var margins = new PulseOffice.Drawing.Shapes.ShapeTextMargins(member.Margins.Left * box.Width, member.Margins.Top * box.Height, member.Margins.Right * box.Width, member.Margins.Bottom * box.Height);
        var lines = StoryIn(member.Story, Inner(box, margins), member.Inset, member.Alignment, id);
        return member.RotationDegrees % 360 == 0 ? lines : [new TurnedBox(box, member.RotationDegrees, lines)];
    }

    private LayoutRect Inner(LayoutRect rect, PulseOffice.Drawing.Shapes.ShapeTextMargins margins) =>
        new(rect.X + margins.Left, rect.Y + margins.Top, margins.Width(rect.Width), margins.Height(rect.Height));

    private IReadOnlyList<LayoutBox> StoryIn(ComposedStory frame, LayoutRect rect, double inset, double alignment, string id)
    {
        var slack = Math.Max(0, rect.Height - 2 * inset - frame.Height) * alignment;
        return stories.Emit(frame, 0, frame.Atoms.Count, rect.X + inset, rect.Y + inset + slack + (frame.Atoms.Count > 0 ? frame.Atoms[0].Top : 0), Math.Max(1, rect.Width - 2 * inset), StoryKind.Frame, id);
    }

    public void Inline(LineBox box, TurnedBox? turn = null)
    {
        foreach (var run in box.Line.Runs.Where(run => run.Kind == GlyphRunKind.Object && run.ObjectId is not null).ToList())
        {
            var item = request.Object(run.ObjectId!);
            var rect = new LayoutRect(box.Left + run.X, box.Baseline - run.Ascent, run.Width, run.Ascent + run.Descent);
            if (turn is not null) rect = CarriedBy(turn, rect);
            var content = item is null ? [] : FrameContent(item.Id, rect);
            _objects.Add(new ObjectBox(run.ObjectId!, rect, ObjectLayer.Inline)
            {
                Content = content,
                FittedHeight = item is not null && Resizes(item) && request.FrameTurn(item.Id) == 0 ? Grown(item, rect).Height : null,
                RotationDegrees = (item?.RotationDegrees ?? 0) + (turn?.RotationDegrees ?? 0),
                FlipHorizontal = item?.FlipHorizontal ?? false,
                FlipVertical = item?.FlipVertical ?? false,
                ZOrder = item?.ZOrder ?? 0,
            });
        }
    }

    private LayoutRect CarriedBy(TurnedBox turn, LayoutRect rect)
    {
        var (sin, cos) = Math.SinCos(turn.RotationDegrees * Math.PI / 180);
        var centerX = turn.Bounds.X + turn.Bounds.Width / 2;
        var centerY = turn.Bounds.Y + turn.Bounds.Height / 2;
        var dx = rect.X + rect.Width / 2 - centerX;
        var dy = rect.Y + rect.Height / 2 - centerY;
        return rect with { X = centerX + dx * cos - dy * sin - rect.Width / 2, Y = centerY + dx * sin + dy * cos - rect.Height / 2 };
    }
}
