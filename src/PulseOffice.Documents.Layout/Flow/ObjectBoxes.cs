using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Shapes;
using ObjectBox = PulseOffice.Documents.Layout.Tree.ObjectBox;

namespace PulseOffice.Documents.Layout.Flow;

public sealed record PageSpot(PageGeometry Page, bool EvenPage);

public interface IObjectBoxes
{
    LayoutRect Grown(IObjectStories objects, AnchoredObject item, LayoutRect rect);

    IReadOnlyList<ObjectBox> Floating(IObjectStories objects, AnchoredObject item, LayoutRect rect, PageSpot spot);

    IReadOnlyList<ObjectBox> In(IObjectStories objects, IReadOnlyList<LayoutBox> content, PageSpot spot);
}

public sealed class ObjectBoxes(IStoryComposer stories, IObjectPlacement placement) : IObjectBoxes
{
    private sealed record Turn(LayoutRect Bounds, double Degrees);

    private sealed record Nest(string? ObjectId, Nest? Outer, IReadOnlyList<Turn> Turns, int ZOrder, bool Behind)
    {
        public static readonly Nest Page = new(null, null, [], int.MinValue, false);

        public double Degrees => Turns.Sum(turn => turn.Degrees);

        public bool Holds(string id) => ObjectId == id || Outer?.Holds(id) == true;
    }

    private sealed record Visit(IObjectStories Objects, PageSpot Spot, List<ObjectBox> Found);

    public LayoutRect Grown(IObjectStories objects, AnchoredObject item, LayoutRect rect)
    {
        if (objects.Frame(item.Id) is not { } frame) return rect;
        var height = frame.Height + 2 * objects.Inset(item.Id);
        if (!FitsShape(item) || frame.Atoms.Count == 0) return rect.Height < height ? rect with { Height = height } : rect;
        var margins = objects.Margins(item.Id, rect.Width, rect.Height);
        if (objects.Turn(item.Id) != 0)
        {
            var across = rect.Width > 0 ? Math.Clamp(margins.Width(rect.Width) / rect.Width, SmallestShare, 1) : 1;
            return rect with { Width = Math.Max(1, height / across) };
        }
        var share = rect.Height > 0 ? Math.Clamp(margins.Height(rect.Height) / rect.Height, SmallestShare, 1) : 1;
        return rect with { Height = Math.Max(1, height / share) };
    }

    private const double SmallestShare = 0.05;

    public IReadOnlyList<ObjectBox> Floating(IObjectStories objects, AnchoredObject item, LayoutRect rect, PageSpot spot)
    {
        var visit = new Visit(objects, spot, []);
        Float(visit, item, rect, Nest.Page);
        return visit.Found;
    }

    public IReadOnlyList<ObjectBox> In(IObjectStories objects, IReadOnlyList<LayoutBox> content, PageSpot spot)
    {
        var visit = new Visit(objects, spot, []);
        Walk(visit, content, Nest.Page);
        return visit.Found;
    }

    private void Walk(Visit visit, IReadOnlyList<LayoutBox> content, Nest nest)
    {
        foreach (var box in content)
        {
            if (box is LineBox line) Line(visit, line, nest);
            else if (box is TableBox table) foreach (var cell in table.Cells) Walk(visit, cell.Content, nest);
            else if (box is TurnedBox turned) Walk(visit, turned.Content, nest with { Turns = [.. nest.Turns, new Turn(turned.Bounds, turned.RotationDegrees)] });
        }
    }

    private void Line(Visit visit, LineBox line, Nest nest)
    {
        foreach (var place in line.Anchored)
        {
            if (nest.Holds(place.ObjectId) || visit.Objects.Object(place.ObjectId) is not { } item) continue;
            var area = place.Area ?? placement.Place(item, new ObjectFrame(visit.Spot.Page, line.ColumnLeft, line.ColumnWidth, line.Top)
            {
                ParagraphHeight = place.ParagraphHeight,
                LineHeight = place.LineHeight,
                EvenPage = visit.Spot.EvenPage,
            });
            Float(visit, item, Grown(visit.Objects, item, area), nest);
        }
        foreach (var run in line.Line.Runs)
        {
            if (run.Kind != GlyphRunKind.Object || run.ObjectId is not { } id || nest.Holds(id)) continue;
            var rect = new LayoutRect(line.Left + run.X, line.Baseline - run.Ascent, run.Width, run.Ascent + run.Descent);
            var item = visit.Objects.Object(id);
            Add(visit, id, item, rect, nest.Behind ? ObjectLayer.Behind : ObjectLayer.Inline, nest,
                item is not null && FitsShape(item) && visit.Objects.Frame(id) is { Atoms.Count: > 0 } && visit.Objects.Turn(id) == 0 ? Grown(visit.Objects, item, rect).Height : null);
        }
    }

    private void Float(Visit visit, AnchoredObject item, LayoutRect rect, Nest nest)
    {
        var layer = nest.Behind || item.InBackground && nest.ObjectId is null ? ObjectLayer.Behind
            : item.Wrap == WrapMode.Through ? ObjectLayer.Front : ObjectLayer.Wrapped;
        Add(visit, item.Id, item, rect, layer, nest, null);
    }

    private void Add(Visit visit, string id, AnchoredObject? item, LayoutRect rect, ObjectLayer layer, Nest nest, double? fitted)
    {
        var bounds = Carried(nest, rect);
        var degrees = (item?.RotationDegrees ?? 0) + nest.Degrees;
        var order = Math.Max(item?.ZOrder ?? 0, nest.ZOrder);
        var content = item is null ? [] : (IReadOnlyList<LayoutBox>)[.. Decorations(visit.Objects, id, bounds), .. Content(visit.Objects, id, bounds)];
        visit.Found.Add(new ObjectBox(id, bounds, layer)
        {
            Content = content,
            FittedHeight = fitted,
            RotationDegrees = degrees,
            FlipHorizontal = item?.FlipHorizontal ?? false,
            FlipVertical = item?.FlipVertical ?? false,
            ZOrder = order,
        });
        if (content.Count > 0) Walk(visit, content, new Nest(id, nest, degrees == 0 ? [] : [new Turn(bounds, degrees)], order, layer == ObjectLayer.Behind));
    }

    private LayoutRect Carried(Nest nest, LayoutRect rect)
    {
        for (var index = nest.Turns.Count - 1; index >= 0; index--)
        {
            var (bounds, degrees) = nest.Turns[index];
            var (sin, cos) = Math.SinCos(degrees * Math.PI / 180);
            var centerX = bounds.X + bounds.Width / 2;
            var centerY = bounds.Y + bounds.Height / 2;
            var dx = rect.X + rect.Width / 2 - centerX;
            var dy = rect.Y + rect.Height / 2 - centerY;
            rect = rect with { X = centerX + dx * cos - dy * sin - rect.Width / 2, Y = centerY + dx * sin + dy * cos - rect.Height / 2 };
        }
        return rect;
    }

    private bool FitsShape(AnchoredObject item) => item.Content is EmbeddedContent { Value: ShapeObject { Style.Text.Autofit: PulseOffice.Text.Rich.TextAutofit.ResizeShape } };

    private IEnumerable<LayoutBox> Decorations(IObjectStories objects, string id, LayoutRect rect)
    {
        if (objects.Look(id) is not { } look) yield break;
        if (look.Background is { } fill && fill >> 24 != 0) yield return new DecorationBox(DecorationKind.FrameBackground, rect, fill, 0) { Owner = id };
        if (look.BorderWidth is > 0 and var width) yield return new DecorationBox(DecorationKind.FrameBorder, rect, look.BorderColor, width) { Owner = id };
    }

    private IReadOnlyList<LayoutBox> Content(IObjectStories objects, string id, LayoutRect rect)
    {
        if (objects.Frame(id) is not { } frame) return [.. objects.Members(id).SelectMany(member => Member(member, rect, id))];
        var inner = Inner(rect, objects.Margins(id, rect.Width, rect.Height));
        var degrees = objects.Turn(id);
        if (degrees == 0) return StoryIn(frame, inner, objects.Inset(id), objects.Alignment(id), id);
        var lying = new LayoutRect(inner.X + (inner.Width - inner.Height) / 2, inner.Y + (inner.Height - inner.Width) / 2, inner.Height, inner.Width);
        return [new TurnedBox(lying, degrees, StoryIn(frame, lying, objects.Inset(id), objects.Alignment(id), id))];
    }

    private IEnumerable<LayoutBox> Member(MemberFrame member, LayoutRect rect, string id)
    {
        var box = new LayoutRect(rect.X + member.X * rect.Width, rect.Y + member.Y * rect.Height, member.Width * rect.Width, member.Height * rect.Height);
        var margins = new ShapeTextMargins(member.Margins.Left * box.Width, member.Margins.Top * box.Height, member.Margins.Right * box.Width, member.Margins.Bottom * box.Height);
        var lines = StoryIn(member.Story, Inner(box, margins), member.Inset, member.Alignment, id);
        return member.RotationDegrees % 360 == 0 ? lines : [new TurnedBox(box, member.RotationDegrees, lines)];
    }

    private LayoutRect Inner(LayoutRect rect, ShapeTextMargins margins) =>
        new(rect.X + margins.Left, rect.Y + margins.Top, margins.Width(rect.Width), margins.Height(rect.Height));

    private IReadOnlyList<LayoutBox> StoryIn(ComposedStory frame, LayoutRect rect, double inset, double alignment, string id)
    {
        var slack = Math.Max(0, rect.Height - 2 * inset - frame.Height) * alignment;
        return stories.Emit(frame, 0, frame.Atoms.Count, rect.X + inset, rect.Y + inset + slack + (frame.Atoms.Count > 0 ? frame.Atoms[0].Top : 0), Math.Max(1, rect.Width - 2 * inset), StoryKind.Frame, id);
    }
}
