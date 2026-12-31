using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;

namespace PulseOffice.Documents.Layout.Flow;

internal sealed record HeldObject(string Id, LayoutRect Area);

internal sealed class ObjectFlow(PaginationRun pagination, PaginationRequest request, IObjectPlacement placement, IObjectObstacles obstacles, IObjectBoxes boxes)
{
    private readonly List<ObjectBox> _objects = [];
    private readonly List<Obstacle> _obstacles = [];
    private readonly HashSet<string> _placedObjects = new(StringComparer.Ordinal);
    private readonly List<HeldObject> _held = [];
    private int _restarts;
    private readonly HashSet<string> _ahead = new(StringComparer.Ordinal);

    public IReadOnlyList<ObjectBox> Boxes => _objects;

    public IReadOnlyList<string> Ahead => [.. _ahead.Order(StringComparer.Ordinal)];

    private PageSpot Spot => new(pagination.Geometry, pagination.EvenPage);

    public IEnumerable<Obstacle> Blocking(IReadOnlyList<Obstacle> candidates, string paragraphId) =>
        _obstacles.Concat(candidates).Where(obstacle => obstacle.Blocks).Select(obstacle => obstacle.For(paragraphId));

    public void Resume(IReadOnlyList<string> ahead) => _ahead.UnionWith(ahead);

    public void OpenPage(int number)
    {
        _obstacles.Clear();
        var geometry = pagination.Geometry;
        _obstacles.AddRange(geometry.Obstacles);
        foreach (var item in request.PageObjects(number))
        {
            AddObject(item, placement.Place(item, new ObjectFrame(geometry, geometry.Body.X, geometry.Body.Width, geometry.Body.Y) { EvenPage = pagination.EvenPage }));
        }
        foreach (var held in _held)
        {
            if (request.Objects.Object(held.Id) is not { } item) continue;
            AddObject(item, held.Area);
            _ahead.Add(held.Id);
        }
    }

    public void Clear()
    {
        _objects.Clear();
        _placedObjects.Clear();
    }

    public void Restart(IReadOnlyList<string> ahead)
    {
        Clear();
        _ahead.Clear();
        _ahead.UnionWith(ahead);
    }

    public void ClosePage()
    {
        Clear();
        _held.Clear();
        _restarts = 0;
    }

    private bool Placed(string id) => _placedObjects.Contains(id) || _ahead.Contains(id);

    public bool HeightDependent(ParagraphEntry entry) =>
        entry.AnchoredObjects.Any(id => !Placed(id) && request.Objects.Object(id) is { } item
            && item.Placement.Vertical is VerticalRelation.Paragraph or VerticalRelation.ParagraphArea
            && item.Placement.VerticalAlign is ObjectAlignment.Center or ObjectAlignment.End or ObjectAlignment.Outside);

    public IReadOnlyList<Obstacle> Candidates(ParagraphEntry entry, double top, double? wrappedHeight = null)
    {
        if (entry.AnchoredObjects.Count == 0) return [];
        var result = new List<Obstacle>();
        ObjectFrame? frame = null;
        foreach (var id in entry.AnchoredObjects)
        {
            if (Placed(id) || request.Objects.Object(id) is not { } item) continue;
            frame ??= Frame(entry, top, wrappedHeight);
            var rect = boxes.Grown(request.Objects, item, placement.Place(item, frame));
            result.Add(obstacles.Of(item, placement.Held(item, rect, Limits(item, rect))));
        }
        return result;
    }

    private LayoutRect Limits(AnchoredObject item, LayoutRect rect)
    {
        var page = pagination.Geometry;
        var startsInText = item.Content is TextBoxContent && rect.Y >= page.Body.Y && rect.Y < pagination.PageBottom && rect.Height <= pagination.PageBottom - page.Body.Y;
        return new LayoutRect(0, 0, page.Width, startsInText ? pagination.PageBottom : page.Height);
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
        return _obstacles.Concat(candidates).Any(obstacle => obstacle.Blocks && obstacle.Rect.Intersects(band));
    }

    public double Below(double left, double width, double top, double height)
    {
        var y = top;
        var moved = true;
        while (moved)
        {
            moved = false;
            foreach (var obstacle in _obstacles.Where(obstacle => obstacle.Blocks))
            {
                var rect = obstacle.Rect;
                if (rect.Right <= left || rect.X >= left + width || rect.Bottom <= y || rect.Y >= y + height) continue;
                y = rect.Bottom;
                moved = true;
            }
        }
        return y;
    }

    public bool Commit(ParagraphEntry entry, IReadOnlyList<Obstacle> candidates, double top)
    {
        if (entry.AnchoredObjects.Count == 0) return true;
        var pending = entry.AnchoredObjects.Where(id => !Placed(id) && request.Objects.Object(id) is not null).Zip(candidates).ToList();
        _ahead.ExceptWith(entry.AnchoredObjects);
        var covering = pending.Where(pair => Covers(pair.Second, top)).Select(pair => new HeldObject(pair.First, pair.Second.Area)).ToList();
        if (covering.Count > 0 && _restarts < MostRestarts)
        {
            _restarts++;
            _held.AddRange(covering);
            return false;
        }
        foreach (var (id, obstacle) in pending) AddObject(request.Objects.Object(id)!, obstacle.Area);
        return true;
    }

    private bool Covers(Obstacle obstacle, double top) =>
        obstacle.Blocks && obstacle.Rect.Y < top
        && pagination.Lines.Any(line => line.Top + line.Line.Height <= top + Epsilon && line.Bounds.Intersects(obstacle.Rect));

    private const double Epsilon = 0.001;

    private const int MostRestarts = 12;

    private void AddObject(AnchoredObject item, LayoutRect rect)
    {
        _placedObjects.Add(item.Id);
        rect = boxes.Grown(request.Objects, item, rect);
        Add(boxes.Floating(request.Objects, item, rect, Spot));
        if (!item.InBackground && item.Wrap != WrapMode.Through) _obstacles.Add(obstacles.Of(item, rect));
    }

    public void Place(IReadOnlyList<LayoutBox> content) => Add(boxes.In(request.Objects, content, Spot));

    private void Add(IReadOnlyList<ObjectBox> added)
    {
        _objects.AddRange(added);
        foreach (var note in added.Select(box => request.Objects.Frame(box.ObjectId)).OfType<ComposedStory>().SelectMany(frame => frame.Atoms).SelectMany(atom => atom.Notes).Distinct())
            pagination.Footnotes.Reserve(note, pagination.Y);
    }
}
