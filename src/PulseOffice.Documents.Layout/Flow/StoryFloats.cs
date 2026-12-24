using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;

namespace PulseOffice.Documents.Layout.Flow;

public sealed record FloatingObject(AnchoredObject Item, double Width, double Height);

public abstract record StorySpace
{
    public static readonly StorySpace Contained = new ContainedSpace(false);

    public static readonly StorySpace Cell = new ContainedSpace(true);

    public virtual bool Leaves(AnchoredObject item) => false;

    public abstract LayoutRect Place(IObjectPlacement placement, AnchoredObject item, StoryLines lines, double width);

    public virtual bool GrowsWith(AnchoredObject item, LayoutRect rect) => true;

    public virtual bool DependsOnOrigin(AnchoredObject item) => false;

    private sealed record ContainedSpace(bool IsCell) : StorySpace
    {
        public override bool Leaves(AnchoredObject item) => IsCell && !item.LayoutInCell;

        public override LayoutRect Place(IObjectPlacement placement, AnchoredObject item, StoryLines lines, double width) => placement.Within(item, lines, width);
    }
}

public sealed record StoryLines(double Top, double Height, double FirstLine);

public sealed record PageSpace(PageGeometry Page, double Left, double Top, bool EvenPage) : StorySpace
{
    private const double LargestShare = 0.5;

    public override LayoutRect Place(IObjectPlacement placement, AnchoredObject item, StoryLines lines, double width) =>
        placement.Place(item, new ObjectFrame(Page, Left, width, Top + lines.Top) { ParagraphHeight = lines.Height, LineHeight = lines.FirstLine, EvenPage = EvenPage }).Offset(-Left, -Top);

    public override bool GrowsWith(AnchoredObject item, LayoutRect rect) => !DependsOnOrigin(item) && rect.Bottom <= Page.Content.Height * LargestShare;

    public override bool DependsOnOrigin(AnchoredObject item) =>
        item.Placement.Vertical is not (VerticalRelation.Paragraph or VerticalRelation.ParagraphArea or VerticalRelation.Line or VerticalRelation.Character);
}

public interface IObjectObstacles
{
    Obstacle Of(AnchoredObject item, LayoutRect rect);
}

public sealed class ObjectObstacles(IObjectOutlines outlines) : IObjectObstacles
{
    private readonly AnchorParagraph _anchors = new();

    public Obstacle Of(AnchoredObject item, LayoutRect rect) =>
        new(new WrapObstacle(Spaced(RotatedRect.Around(rect, item.RotationDegrees), item), item.Wrap) { Outline = outlines.Outline(item, rect), Spread = item.WrapSpacing }, rect)
        {
            OnlyParagraph = item.WrapFirstParagraph ? item.Anchor.Accept(_anchors) : null,
        };

    private LayoutRect Spaced(LayoutRect rect, AnchoredObject item)
    {
        var spacing = item.WrapSpacing;
        return new LayoutRect(
            rect.X - spacing.Left.ToPoints(),
            rect.Y - spacing.Top.ToPoints(),
            rect.Width + spacing.Left.ToPoints() + spacing.Right.ToPoints(),
            rect.Height + spacing.Top.ToPoints() + spacing.Bottom.ToPoints());
    }
}

public sealed record Obstacle(WrapObstacle Shape, LayoutRect Area)
{
    public LayoutRect Rect => Shape.Rect;

    public WrapMode Mode => Shape.Mode;

    public string? OnlyParagraph { get; init; }

    public bool Blocks => Mode != WrapMode.Through;

    public Obstacle For(string paragraphId) => OnlyParagraph is { } only && only != paragraphId && Blocks ? this with { Shape = Shape with { Mode = WrapMode.None, Outline = null } } : this;
}

public sealed record WrappedPiece(ComposedLine Line, double Left);

public sealed record WrapBand(IReadOnlyList<WrapObstacle> Obstacles, double Left, double Width);

public interface IWrappedRows
{
    IReadOnlyList<WrappedPiece> Pieces(ParagraphEntry entry, WrapBand band, double y, double probeHeight, IReadOnlyList<WrapSegment> segments, int start, int index);
}

public sealed class WrappedRows(IWrapSegments wrap) : IWrappedRows
{
    private const double Epsilon = 0.001;

    private const int RowPasses = 3;

    public IReadOnlyList<WrappedPiece> Pieces(ParagraphEntry entry, WrapBand band, double y, double probeHeight, IReadOnlyList<WrapSegment> segments, int start, int index)
    {
        var height = probeHeight;
        var pieces = Compose(entry, band.Width, segments, start, index);
        for (var pass = 0; pass < RowPasses && pieces.Count > 0; pass++)
        {
            var tallest = pieces.Max(piece => piece.Line.Height);
            if (tallest <= height + Epsilon) break;
            height = tallest;
            segments = wrap.Free(band.Obstacles, band.Left, band.Width, y, height);
            pieces = segments.Count == 0 ? [] : Compose(entry, band.Width, segments, start, index);
        }
        return pieces;
    }

    private List<WrappedPiece> Compose(ParagraphEntry entry, double width, IReadOnlyList<WrapSegment> segments, int start, int index)
    {
        var pieces = new List<WrappedPiece>();
        for (var s = 0; s < segments.Count; s++)
        {
            var segment = segments[s];
            var line = entry.LineIn(width, segment.Left, segment.Right, start, index);
            if (line.Broken && segments.Count > 1 && (s < segments.Count - 1 || pieces.Count > 0)) continue;
            index++;
            pieces.Add(new WrappedPiece(line, segment.Left));
            start = line.Next;
            if (line.IsLast || line.Forced || start >= entry.Shaped.Text.Length) break;
        }
        return pieces;
    }
}

public sealed record StoryRow(double Top, double Height, IReadOnlyList<LineBox> Lines, int Start, int Index);

public interface IStoryFloats
{
    IStoryFlow Open(StorySpace space, double width);
}

public interface IStoryFlow
{
    double Bottom { get; }

    bool DependsOnOrigin { get; }

    IEnumerable<StoryRow> Paragraph(ParagraphEntry entry, double top, int start = 0, int index = 0);

    void Withdraw(ParagraphEntry entry);

    double Below(double left, double width, double top, double height);
}

public sealed class StoryFloats(IObjectPlacement placement, IObjectObstacles obstacles, IWrapSegments wrap, IWrappedRows rows) : IStoryFloats
{
    public IStoryFlow Open(StorySpace space, double width) => new Flow(this, space, width);

    private sealed record Placed(ParagraphEntry Entry, Obstacle Obstacle, bool Grows);

    private sealed class Flow(StoryFloats owner, StorySpace space, double width) : IStoryFlow
    {
        private readonly List<Placed> _placed = [];

        public double Bottom => _placed.Where(item => item.Grows).Select(item => item.Obstacle.Rect.Bottom).DefaultIfEmpty(0).Max();

        public bool DependsOnOrigin { get; private set; }

        public void Withdraw(ParagraphEntry entry) => _placed.RemoveAll(item => ReferenceEquals(item.Entry, entry));

        public IEnumerable<StoryRow> Paragraph(ParagraphEntry entry, double top, int start = 0, int index = 0)
        {
            var arrived = start == 0 && index == 0 ? Arrive(entry, top) : [];
            var blocking = _placed.Count == 0 ? [] : _placed.Where(item => item.Obstacle.Blocks && item.Obstacle.Rect.Bottom > top).Select(item => item.Obstacle.For(entry.Block.Id).Shape).ToList();
            var first = true;
            foreach (var row in blocking.Count == 0 ? Plain(entry, top, start, index) : Wrapped(entry, blocking, top, start, index))
            {
                yield return first && arrived.Count > 0 ? row with { Lines = [row.Lines[0].Holding(arrived), .. row.Lines.Skip(1)] } : row;
                first = false;
            }
        }

        public double Below(double left, double across, double top, double height)
        {
            var y = top;
            while (_placed.Select(item => item.Obstacle).FirstOrDefault(item => item.Blocks && item.Rect.Right > left && item.Rect.X < left + across && item.Rect.Bottom > y && item.Rect.Y < y + height) is { } hit) y = hit.Rect.Bottom;
            return y;
        }

        private List<AnchoredPlace> Arrive(ParagraphEntry entry, double top)
        {
            var places = new List<AnchoredPlace>();
            if (entry.Floating.Count == 0) return places;
            var composed = entry.Lines(width);
            var lines = new StoryLines(top, composed.Sum(line => line.Height), composed.Count > 0 ? composed[0].Height : double.NaN);
            foreach (var floating in entry.Floating)
            {
                var item = floating.Item;
                if (space.Leaves(item))
                {
                    places.Add(new AnchoredPlace(item.Id, null, lines.Height, lines.FirstLine));
                    continue;
                }
                DependsOnOrigin |= space.DependsOnOrigin(item);
                var area = space.Place(owner.Placement, item, lines, width) with { Width = floating.Width, Height = floating.Height };
                places.Add(new AnchoredPlace(item.Id, area, lines.Height, lines.FirstLine));
                if (item.InBackground || item.Wrap == WrapMode.Through) continue;
                var obstacle = owner.Obstacles.Of(item, area);
                if (double.IsFinite(obstacle.Rect.Bottom) && double.IsFinite(obstacle.Rect.Y)) _placed.Add(new Placed(entry, obstacle, space.GrowsWith(item, area)));
            }
            return places;
        }

        private IEnumerable<StoryRow> Plain(ParagraphEntry entry, double top, int start, int index)
        {
            var y = top;
            foreach (var line in start > 0 || index > 0 ? entry.LinesFrom(width, start, index) : entry.Lines(width))
            {
                yield return new StoryRow(y, line.Height, [new LineBox(line, 0, y)], start, line.Index);
                y += line.Height;
                start = line.Next;
            }
        }

        private IEnumerable<StoryRow> Wrapped(ParagraphEntry entry, IReadOnlyList<WrapObstacle> blocking, double top, int start, int index)
        {
            var band = new WrapBand(blocking, 0, width);
            var end = blocking.Max(obstacle => obstacle.Rect.Bottom);
            var y = top;
            while (true)
            {
                var probe = entry.LineIn(width, 0, width, start, index);
                var segments = y >= end ? [new WrapSegment(0, width)] : owner.Wrap.Free(blocking, 0, width, y, probe.Height);
                if (segments.Count == 0)
                {
                    var below = blocking.Where(obstacle => obstacle.Rect.Y < y + probe.Height && obstacle.Rect.Bottom > y).Select(obstacle => obstacle.Rect.Bottom).DefaultIfEmpty(y + probe.Height).Min();
                    y = Math.Max(below, y + 1);
                    continue;
                }
                var pieces = owner.Rows.Pieces(entry, band, y, probe.Height, segments, start, index);
                if (pieces.Count == 0)
                {
                    y += Math.Max(1, probe.Height);
                    continue;
                }
                var height = pieces.Max(piece => piece.Line.Height);
                var row = y;
                yield return new StoryRow(row, height, [.. pieces.Select(piece => new LineBox(piece.Line, piece.Left, row))], start, index);
                y += height;
                index += pieces.Count;
                start = pieces[^1].Line.Next;
                if (pieces[^1].Line.IsLast) yield break;
            }
        }
    }

    private IObjectPlacement Placement { get; } = placement;

    private IObjectObstacles Obstacles { get; } = obstacles;

    private IWrapSegments Wrap { get; } = wrap;

    private IWrappedRows Rows { get; } = rows;
}
