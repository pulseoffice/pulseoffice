namespace PulseOffice.Drawing.Layout;

public readonly record struct DistributedBox(string Id, double Start, double Size);

public interface IBoxDistribution
{
    IReadOnlyList<DistributedBox> EqualGaps(IReadOnlyList<DistributedBox> boxes);

    IReadOnlyList<DistributedBox> EqualGapsWithin(IReadOnlyList<DistributedBox> boxes, double start, double end);
}

public sealed class BoxDistribution : IBoxDistribution
{
    public IReadOnlyList<DistributedBox> EqualGaps(IReadOnlyList<DistributedBox> boxes)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        if (boxes.Count < 3 || !Finite(boxes)) return boxes;
        return Spread(Ordered(boxes), boxes.Min(box => box.Start), boxes.Max(box => box.Start + box.Size));
    }

    public IReadOnlyList<DistributedBox> EqualGapsWithin(IReadOnlyList<DistributedBox> boxes, double start, double end)
    {
        ArgumentNullException.ThrowIfNull(boxes);
        if (boxes.Count == 0 || !Finite(boxes) || !double.IsFinite(start) || !double.IsFinite(end)) return boxes;
        if (boxes.Count == 1) return [boxes[0] with { Start = start + (end - start - boxes[0].Size) / 2 }];
        return Spread(Ordered(boxes), start, end);
    }

    private static bool Finite(IReadOnlyList<DistributedBox> boxes) =>
        boxes.All(box => double.IsFinite(box.Start) && double.IsFinite(box.Size));

    private static List<DistributedBox> Ordered(IReadOnlyList<DistributedBox> boxes) => boxes
        .Select((box, index) => (box, index))
        .OrderBy(entry => entry.box.Start + entry.box.Size / 2)
        .ThenBy(entry => entry.index)
        .Select(entry => entry.box)
        .ToList();

    private static List<DistributedBox> Spread(List<DistributedBox> ordered, double start, double end)
    {
        var gap = (end - start - ordered.Sum(box => box.Size)) / (ordered.Count - 1);
        var result = new List<DistributedBox>(ordered.Count);
        var cursor = start;
        foreach (var box in ordered)
        {
            result.Add(box with { Start = cursor });
            cursor += box.Size + gap;
        }
        return result;
    }
}
