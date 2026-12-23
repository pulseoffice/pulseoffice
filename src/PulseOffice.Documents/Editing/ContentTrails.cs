using PulseOffice.Documents.Blocks;

namespace PulseOffice.Documents.Editing;

public sealed record TrailStep(BlockContainer Container, int Index)
{
    public Block Block => Container[Index];
}

public sealed record ContentTrail(ParagraphBlock Paragraph, BlockContainer Story, IReadOnlyList<TrailStep> Steps, IReadOnlyList<int> Order)
{
    public int Depth => Steps.Count;
}

public sealed record TrailPoint(ContentTrail Trail, int Offset)
{
    public int CompareTo(TrailPoint other)
    {
        var count = Math.Min(Trail.Order.Count, other.Trail.Order.Count);
        for (var i = 0; i < count; i++)
        {
            var difference = Trail.Order[i].CompareTo(other.Trail.Order[i]);
            if (difference != 0) return difference;
        }
        var depth = Trail.Order.Count.CompareTo(other.Trail.Order.Count);
        return depth != 0 ? depth : Offset.CompareTo(other.Offset);
    }
}

public sealed record TrailBound(TrailPoint Point, int Level)
{
    public int Index => Point.Trail.Steps[Level].Index;

    public bool IsLeaf => Level == Point.Trail.Depth - 1;

    public TrailBound Inner => IsLeaf ? this : new TrailBound(Point, Level + 1);

    public BlockContainer Container => Point.Trail.Steps[Level].Container;
}

public interface IContentTrails
{
    ContentTrail Find(TextDocument document, string paragraphId);

    TrailPoint Point(TextDocument document, DocumentPosition position);

    int CommonDepth(ContentTrail first, ContentTrail second);
}

public sealed class ContentTrails(IStoryCatalog stories) : IContentTrails
{
    private readonly NestedContainers _nested = new();
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<TextDocument, Dictionary<string, ContentTrail>> _found = new();

    public ContentTrail Find(TextDocument document, string paragraphId)
    {
        ArgumentNullException.ThrowIfNull(document);
        var found = _found.GetOrCreateValue(document);
        lock (found)
        {
            if (found.TryGetValue(paragraphId, out var known) && Holds(known)) return known;
            found.Remove(paragraphId);
        }
        foreach (var story in stories.Stories(document))
        {
            if (Search(story, paragraphId, [], []) is not { } trail) continue;
            var located = trail with { Story = story };
            if (located.Depth == 1)
                lock (found) found[paragraphId] = located;
            return located;
        }
        throw new KeyNotFoundException($"Paragraph '{paragraphId}' not found.");
    }

    private static bool Holds(ContentTrail trail) =>
        trail.Steps is [var step] && ReferenceEquals(step.Container, trail.Story)
        && step.Index < step.Container.Count && ReferenceEquals(step.Container[step.Index], trail.Paragraph);

    public TrailPoint Point(TextDocument document, DocumentPosition position) => new(Find(document, position.ParagraphId), position.Offset);

    public int CommonDepth(ContentTrail first, ContentTrail second)
    {
        var depth = 0;
        var count = Math.Min(first.Depth, second.Depth);
        while (depth < count && ReferenceEquals(first.Steps[depth].Container, second.Steps[depth].Container))
        {
            depth++;
        }
        return depth;
    }

    private ContentTrail? Search(BlockContainer container, string paragraphId, IReadOnlyList<TrailStep> steps, IReadOnlyList<int> order)
    {
        for (var index = 0; index < container.Count; index++)
        {
            var block = container[index];
            if (block is ParagraphBlock paragraph)
            {
                if (paragraph.Id == paragraphId) return new ContentTrail(paragraph, container, [.. steps, new TrailStep(container, index)], [.. order, index]);
                continue;
            }
            foreach (var nested in block.Accept(_nested))
            {
                var found = Search(nested.Container, paragraphId, [.. steps, new TrailStep(container, index)], [.. order, index, .. nested.Steps]);
                if (found is not null) return found;
            }
        }
        return null;
    }
}
