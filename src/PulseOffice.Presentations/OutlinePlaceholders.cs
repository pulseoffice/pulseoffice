using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations;

public interface IOutlinePlaceholders
{
    IReadOnlyList<TextElement> Of(Slide slide);

    IReadOnlyList<(TextElement Placeholder, IReadOnlyList<T> Lines)> Split<T>(Slide slide, IReadOnlyList<T> lines);
}

public sealed class OutlinePlaceholders : IOutlinePlaceholders
{
    public IReadOnlyList<TextElement> Of(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return [.. slide.Elements.OfType<TextElement>()
            .Where(element => element.Text.Role is PlaceholderRole.Body or PlaceholderRole.Text or PlaceholderRole.Subtitle && element.Text.Slot?.IsChrome != true)
            .OrderBy(element => element.Bounds.Left.Value / 1440)
            .ThenBy(element => element.Bounds.Top.Value)];
    }

    public IReadOnlyList<(TextElement Placeholder, IReadOnlyList<T> Lines)> Split<T>(Slide slide, IReadOnlyList<T> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);
        var bodies = Of(slide);
        var result = new List<(TextElement, IReadOnlyList<T>)>(bodies.Count);
        var taken = 0;
        for (var index = 0; index < bodies.Count; index++)
        {
            var count = index == bodies.Count - 1 ? lines.Count - taken : Math.Min(Rendered(bodies[index]), lines.Count - taken);
            result.Add((bodies[index], [.. lines.Skip(taken).Take(count)]));
            taken += count;
        }
        return result;
    }

    private int Rendered(TextElement element) => element.Text.IsEmpty ? 0 : element.Text.Paragraphs.Count;
}
