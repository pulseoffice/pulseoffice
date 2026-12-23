using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Layout.Flow;

public sealed record PageHeading(string Label, string Text);

public sealed class PageChapters(IReadOnlyList<PageHeading?> levels) : IEquatable<PageChapters>
{
    public PageHeading? At(int level)
    {
        for (var current = Math.Clamp(level, 1, levels.Count); current >= 1; current--)
            if (levels[current - 1] is { } heading) return heading;
        return null;
    }

    public string Text(TextRun run)
    {
        var level = int.TryParse(run.FieldDetail?.Value, System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var parsed) ? parsed : 1;
        if (At(level) is not { } heading) return string.Empty;
        return run.FieldArgument switch
        {
            "number" => heading.Label,
            "number-and-name" => (heading.Label + " " + heading.Text).Trim(),
            _ => heading.Text,
        };
    }

    public bool Equals(PageChapters? other) => other is not null && levels.SequenceEqual(other.Levels);

    public override bool Equals(object? obj) => Equals(obj as PageChapters);

    public override int GetHashCode() => levels.Aggregate(0, (hash, heading) => HashCode.Combine(hash, heading));

    private IReadOnlyList<PageHeading?> Levels => levels;
}

public interface IPageChapterRuns
{
    IReadOnlyList<PageChapters?> Chapters(TextDocument document, IReadOnlyList<PageBox> pages, IReadOnlyList<FlowItem> flow);
}

public sealed class PageChapterRuns(IBlockTree tree, IDocumentOutline outline) : IPageChapterRuns
{
    public IReadOnlyList<PageChapters?> Chapters(TextDocument document, IReadOnlyList<PageBox> pages, IReadOnlyList<FlowItem> flow)
    {
        ArgumentNullException.ThrowIfNull(document);
        ArgumentNullException.ThrowIfNull(pages);
        ArgumentNullException.ThrowIfNull(flow);
        var result = new PageChapters?[pages.Count];
        if (pages.Count == 0 || !Present(document)) return result;
        var headings = Headings(document, flow);
        var running = new PageHeading?[ChapterLevels.Deepest];
        var next = 0;
        for (var page = 0; page < pages.Count; page++)
        {
            var end = page + 1 < pages.Count ? pages[page + 1].Start : null;
            var before = (PageHeading?[])running.Clone();
            var first = new PageHeading?[ChapterLevels.Deepest];
            while (next < headings.Count && OnOrBefore(headings[next].Index, end))
            {
                var (index, level, heading) = headings[next++];
                var begunEarlier = index < pages[page].Start.FlowIndex || index == pages[page].Start.FlowIndex && pages[page].Start.Line > 0;
                if (begunEarlier) Enter(before, level, heading);
                else
                    for (var deeper = level; deeper <= ChapterLevels.Deepest; deeper++) first[deeper - 1] ??= heading;
                Enter(running, level, heading);
            }
            var chapters = new PageHeading?[ChapterLevels.Deepest];
            for (var level = 1; level <= ChapterLevels.Deepest; level++)
                chapters[level - 1] = first[level - 1] ?? new PageChapters(before).At(level);
            result[page] = new PageChapters(chapters);
        }
        return result;
    }

    private static bool OnOrBefore(int index, PageStart? end) =>
        end is null || index < end.FlowIndex || index == end.FlowIndex && end.Line > 0;

    private static void Enter(PageHeading?[] chapters, int level, PageHeading heading)
    {
        chapters[level - 1] = heading;
        for (var deeper = level; deeper < chapters.Length; deeper++) chapters[deeper] = null;
    }

    private List<(int Index, int Level, PageHeading Heading)> Headings(TextDocument document, IReadOnlyList<FlowItem> flow)
    {
        var headings = new List<(int, int, PageHeading)>();
        for (var index = 0; index < flow.Count; index++)
        {
            if (flow[index] is not ParagraphEntry { Story: StoryKind.Body } entry || entry.Block.Text.Trim().Length == 0) continue;
            if (outline.LevelOf(document, entry.Block) is not { } level) continue;
            headings.Add((index, Math.Clamp(level, 1, ChapterLevels.Deepest), new PageHeading(entry.Label.Trim(), entry.Block.Text.Trim())));
        }
        return headings;
    }

    private bool Present(TextDocument document)
    {
        foreach (var style in document.Styles.Page.All)
            foreach (var content in new[] { style.Header, style.Footer })
            {
                if (!content.Enabled) continue;
                foreach (var container in new[] { content.Default, content.First, content.Even }.OfType<BlockContainer>())
                    if (tree.Paragraphs(container).Any(paragraph => paragraph.Content.Runs.Any(run => run.Field == TextFieldKind.Chapter))) return true;
            }
        return false;
    }
}
