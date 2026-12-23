using System.Runtime.CompilerServices;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.Layout.Queries;

public interface ILineNumbers
{
    IReadOnlyDictionary<LineBox, int> Number(DocumentLayout layout, LineNumbering numbering, IReadOnlyDictionary<string, int> restarts);

    IReadOnlyDictionary<LineBox, int> Number(DocumentLayout layout, LineNumbering numbering, IReadOnlyDictionary<string, int> restarts, IReadOnlySet<string> unnumbered) =>
        Number(layout, numbering, restarts);
}

public sealed class LineNumbers : ILineNumbers
{
    private sealed record Numbered(LineNumbering Numbering, IReadOnlyDictionary<string, int> Restarts, IReadOnlySet<string> Unnumbered, IReadOnlyDictionary<LineBox, int> Numbers);

    private static readonly IReadOnlySet<string> NoneUnnumbered = new HashSet<string>(StringComparer.Ordinal);

    private readonly ConditionalWeakTable<DocumentLayout, Numbered> _cache = [];

    public IReadOnlyDictionary<LineBox, int> Number(DocumentLayout layout, LineNumbering numbering, IReadOnlyDictionary<string, int> restarts) =>
        Number(layout, numbering, restarts, NoneUnnumbered);

    public IReadOnlyDictionary<LineBox, int> Number(DocumentLayout layout, LineNumbering numbering, IReadOnlyDictionary<string, int> restarts, IReadOnlySet<string> unnumbered)
    {
        if (_cache.TryGetValue(layout, out var cached) && cached.Numbering == numbering && SameRestarts(cached.Restarts, restarts) && cached.Unnumbered.SetEquals(unnumbered)) return cached.Numbers;
        var numbers = new Dictionary<LineBox, int>(ReferenceEqualityComparer.Instance);
        var start = Math.Max(1, numbering.Start) - 1;
        var count = start;
        string? section = null;
        foreach (var page in layout.Pages)
        {
            if (numbering.RestartEachPage || numbering.RestartEachSection && section is not null && section != page.StyleName) count = start;
            section = page.StyleName;
            foreach (var line in ReadingOrder(page))
            {
                if (line.Line.IsFirst && restarts.TryGetValue(line.ParagraphId, out var restart)) count = Math.Max(1, restart) - 1;
                if (unnumbered.Contains(line.ParagraphId)) continue;
                if (!numbering.CountBlankLines && line.Line.Runs.All(run => run.Text.Trim().Length == 0)) continue;
                numbers[line] = ++count;
            }
        }
        _cache.AddOrUpdate(layout, new Numbered(numbering, restarts, unnumbered, numbers));
        return numbers;
    }

    private IEnumerable<LineBox> ReadingOrder(PageBox page)
    {
        var columns = page.Columns.Where(area => area.Kind == AreaKind.Column).ToList();
        return page.Lines.Where(line => line.Story == StoryKind.Body)
            .Select(line => (Line: line, Column: columns.FirstOrDefault(area => Contains(area.Bounds, line))))
            .OrderBy(entry => entry.Column?.Bounds.Y ?? entry.Line.Top)
            .ThenBy(entry => entry.Column?.Bounds.X ?? 0)
            .ThenBy(entry => entry.Line.Top)
            .ThenBy(entry => entry.Line.Left)
            .Select(entry => entry.Line);
    }

    private static bool Contains(LayoutRect area, LineBox line) =>
        line.Left >= area.X - Tolerance && line.Left < area.X + area.Width && line.Top >= area.Y - Tolerance && line.Top < area.Y + area.Height;

    private const double Tolerance = 0.5;

    private static bool SameRestarts(IReadOnlyDictionary<string, int> cached, IReadOnlyDictionary<string, int> current) =>
        ReferenceEquals(cached, current) || cached.Count == current.Count && cached.All(pair => current.TryGetValue(pair.Key, out var value) && value == pair.Value);
}
