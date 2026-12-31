using Avalonia;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Text.Rich;

namespace PulseOffice.Presentations.UI.Rendering;

public interface IRevealUnitCentres
{
    IReadOnlyDictionary<int, Point> Centres(RichText text, IReadOnlyList<int> units, IReadOnlySet<int> wanted, Rect bounds, ITextTheme theme, TextFields fields, double scale);
}

public sealed class RevealUnitCentres(ITextFrameComposer composer) : IRevealUnitCentres
{
    public IReadOnlyDictionary<int, Point> Centres(RichText text, IReadOnlyList<int> units, IReadOnlySet<int> wanted, Rect bounds, ITextTheme theme, TextFields fields, double scale)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(units);
        ArgumentNullException.ThrowIfNull(wanted);
        var composed = composer.Compose(text, bounds, theme, fields, scale);
        var starts = ParagraphStarts(text);
        var areas = new Dictionary<int, Rect>();
        var counted = -1;
        for (var index = 0; index < composed.Lines.Count; index++)
        {
            var line = composed.Lines[index];
            if (line.Offset == 0) counted++;
            var paragraph = IndexOf(text, line.Paragraph) ?? Math.Clamp(counted, 0, starts.Count - 1);
            foreach (var segment in line.Segments)
                Collect(composed, index, segment, at => starts[paragraph] + line.CharacterAt(at), units, wanted, areas);
        }
        return areas.ToDictionary(entry => entry.Key, entry => entry.Value.TransformToAABB(composed.Placement).Center);
    }

    private void Collect(ComposedTextFrame composed, int line, TypesetSegment segment, Func<int, int> character, IReadOnlyList<int> units, IReadOnlySet<int> wanted, Dictionary<int, Rect> areas)
    {
        var origin = composed.Origin(line, segment);
        var at = segment.Start;
        while (at < segment.End)
        {
            var position = character(at);
            if (position >= units.Count) return;
            var unit = units[position];
            var end = at + 1;
            while (end < segment.End && character(end) < units.Count && units[character(end)] == unit) end++;
            if (wanted.Contains(unit) && segment.Text.SafeHighlight(origin, at - segment.Start, end - at) is { } area && area.Bounds.Width > 0)
                areas[unit] = areas.TryGetValue(unit, out var known) ? known.Union(area.Bounds) : area.Bounds;
            at = end;
        }
    }

    private IReadOnlyList<int> ParagraphStarts(RichText text)
    {
        var starts = new List<int>(Math.Max(1, text.Paragraphs.Count));
        var position = 0;
        foreach (var paragraph in text.Paragraphs)
        {
            starts.Add(position);
            position += paragraph.EffectiveRuns().Sum(run => run.Text.Length) + 1;
        }
        if (starts.Count == 0) starts.Add(0);
        return starts;
    }

    private int? IndexOf(RichText text, TextParagraph paragraph)
    {
        for (var index = 0; index < text.Paragraphs.Count; index++)
            if (ReferenceEquals(text.Paragraphs[index], paragraph)) return index;
        return null;
    }
}
