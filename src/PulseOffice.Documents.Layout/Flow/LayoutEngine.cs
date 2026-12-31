using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;

namespace PulseOffice.Documents.Layout.Flow;

public interface IDocumentLayoutEngine
{
    DocumentLayout Layout(TextDocument document);

    DocumentLayout Layout(TextDocument document, IPaginationObserver observer);

    DocumentLayout Relayout(TextDocument document, DocumentLayout previous);

    void Invalidate();
}

public sealed class DocumentLayoutEngine(
    IFlowBuilder builder,
    IStoryComposer stories,
    IPageGeometries geometries,
    IPageFrames frames,
    IPaginator paginator,
    IPageCountFields counts,
    ISectionPageRuns sectionPages,
    IPageChapterRuns chapterRuns,
    IPageNumberText numbers,
    IObjectStoriesFactory objectStories,
    INotePageRecord notePages,
    IContinuousLayout continuous) : IDocumentLayoutEngine
{
    private const int CountPasses = 4;

    private readonly Dictionary<string, PageGeometry> _geometries = new(StringComparer.Ordinal);
    private (StyleSheet? Sheet, long Version) _styles;

    public void Invalidate()
    {
        builder.Clear();
        frames.Clear();
        _geometries.Clear();
    }

    public DocumentLayout Layout(TextDocument document) => Layout(document, 1, new PaginationObserver(null, CancellationToken.None));

    public DocumentLayout Layout(TextDocument document, IPaginationObserver observer) => Layout(document, 1, observer);

    private DocumentLayout Layout(TextDocument document, int estimate) => Layout(document, estimate, new PaginationObserver(null, CancellationToken.None));

    private DocumentLayout Layout(TextDocument document, int estimate, IPaginationObserver observer)
    {
        Synchronize(document.Styles);
        var usesCount = counts.Present(document);
        var perPage = PageNotes(document);
        var count = estimate;
        IReadOnlyDictionary<string, int>? onPage = null;
        List<FlowItem> flow;
        IReadOnlyList<PageBox> pages;
        var pass = 0;
        while (true)
        {
            flow = Flow(document, Text(document, count), onPage, out var notes, out var objects);
            pages = paginator.Paginate(Request(document, flow, notes, objects, [], new PageStart(0, 0, document.InitialPageStyle), null, count) with { Observer = observer });
            var changed = false;
            if (usesCount && pages.Count != count)
            {
                count = pages.Count;
                changed = true;
            }
            if (perPage)
            {
                var positions = NotePositions(document, pages);
                if (onPage is null || positions.Count != onPage.Count || positions.Any(pair => !onPage.TryGetValue(pair.Key, out var value) || value != pair.Value))
                {
                    onPage = positions;
                    changed = true;
                }
            }
            if (!changed || ++pass >= CountPasses) break;
        }
        if (onPage is not null && continuous.Page is null) notePages.Remember(document, onPage);
        return Finish(document, pages, flow, [.. flow.Select(item => item.Key)], frames.Signature(document));
    }

    private bool PageNotes(TextDocument document) => document.Notes.FootnoteSettings.Restart == NoteNumbering.Page && document.Notes.All.Any(note => note.Kind == NoteKind.Footnote);

    private Dictionary<string, int> NotePositions(TextDocument document, IReadOnlyList<PageBox> pages)
    {
        var footnotes = document.Notes.All.Where(note => note.Kind == NoteKind.Footnote).Select(note => note.Id).ToHashSet(StringComparer.Ordinal);
        var positions = new Dictionary<string, int>(StringComparer.Ordinal);
        var order = builder.Number(document).Footnotes.Select((id, index) => (id, index)).ToDictionary(pair => pair.id, pair => pair.index, StringComparer.Ordinal);
        foreach (var page in pages)
        {
            var index = 0;
            var lines = page.Lines.Concat(page.Objects.SelectMany(item => item.Lines));
            foreach (var id in lines.SelectMany(line => line.Line.Notes).Where(footnotes.Contains).Distinct().OrderBy(id => order.GetValueOrDefault(id, int.MaxValue)))
            {
                if (positions.TryAdd(id, index)) index++;
            }
        }
        return positions;
    }

    private string Text(int count) => count.ToString(System.Globalization.CultureInfo.InvariantCulture);

    private string Text(TextDocument document, int count) => numbers.Render(numbers.FormatOf(document.Styles, document.InitialPageStyle), count);

    public DocumentLayout Relayout(TextDocument document, DocumentLayout previous)
    {
        var estimate = Math.Max(1, previous.Pages.Count);
        if (!Synchronize(document.Styles) || PageNotes(document)) return Layout(document, estimate);
        var signature = frames.Signature(document);
        if (previous.Signature is null || !previous.Signature.Matches(signature))
        {
            frames.Clear();
            _geometries.Clear();
            return Layout(document, estimate);
        }
        var flow = Flow(document, Text(document, estimate), null, out var notes, out var objects);
        var keys = flow.Select(entry => entry.Key).ToList();
        var old = previous.Flow;
        var prefix = 0;
        while (prefix < keys.Count && prefix < old.Count && keys[prefix].Matches(old[prefix])) prefix++;
        if (prefix == keys.Count && prefix == old.Count) return previous;
        var suffix = 0;
        while (suffix < keys.Count - prefix && suffix < old.Count - prefix && keys[^(suffix + 1)].Matches(old[^(suffix + 1)])) suffix++;
        var boundary = SectionStart(flow, prefix);
        var resumePage = 0;
        for (var page = 0; page < previous.Pages.Count; page++)
        {
            if (previous.Pages[page].Start.FlowIndex < boundary) resumePage = page;
        }
        resumePage = Math.Max(0, resumePage - 1);
        var resume = resumePage == 0 ? new PageStart(0, 0, document.InitialPageStyle) : previous.Pages[resumePage].Start;
        var stable = !document.Styles.Page.All.Any(style => style.EvenPagesDifferent || style.Usage != PageUsage.All) && !document.Objects.All.Any(item => item.Anchor is PageAnchor || item.Placement.HorizontalAlign is ObjectAlignment.Inside or ObjectAlignment.Outside);
        var probe = new SuffixProbe(previous, keys.Count - suffix, keys.Count - old.Count, stable);
        var pages = paginator.Paginate(Request(document, flow, notes, objects, [.. previous.Pages.Take(resumePage)], resume, probe, estimate));
        if (pages.Count != estimate && counts.Present(document)) return Layout(document, pages.Count);
        return Finish(document, pages, flow, keys, signature);
    }

    private int SectionStart(IReadOnlyList<FlowItem> flow, int index)
    {
        var depth = 0;
        var start = index;
        for (var i = Math.Min(index, flow.Count) - 1; i >= 0; i--)
        {
            if (flow[i] is SectionEndItem) depth++;
            else if (flow[i] is SectionStartItem)
            {
                if (depth == 0) start = i;
                else depth--;
            }
        }
        return start;
    }

    private DocumentLayout Finish(TextDocument document, IReadOnlyList<PageBox> pages, IReadOnlyList<FlowItem> flow, IReadOnlyList<FlowKey> keys, FlowKey signature)
    {
        var decorated = new List<PageBox>(pages.Count);
        var sections = sectionPages.Sections(pages, flow);
        var chapters = chapterRuns.Chapters(document, pages, flow);
        for (var i = 0; i < pages.Count; i++)
        {
            var first = i == 0 || pages[i - 1].StyleName != pages[i].StyleName;
            var stories = frames.Stories(document, pages[i], pages.Count, first, sections[i], chapters[i]);
            decorated.Add(stories == PageStories.None && pages[i].Stories == PageStories.None ? pages[i] : pages[i].WithStories(stories));
        }
        return new DocumentLayout(decorated, keys) { Signature = signature };
    }

    private PaginationRequest Request(TextDocument document, IReadOnlyList<FlowItem> flow, FlowContext notes, IObjectStories objects, IReadOnlyList<PageBox> prefix, PageStart resume, IConvergenceProbe? probe, int count)
    {
        var noteStories = new Dictionary<(string, double), ComposedStory?>();
        var notices = new Dictionary<(string, double), ComposedStory>();
        var pageObjects = document.Objects.All.Where(item => item.Anchor is PageAnchor).ToList();
        return new PaginationRequest(flow, (name, side) => frames.Geometry(document, Geometry(document.Styles, name), side), document.InitialPageStyle, prefix, resume, probe)
        {
            Note = (id, width) =>
            {
                if (noteStories.TryGetValue((id, width), out var story)) return story;
                var note = document.Notes.Find(id);
                story = note is null || note.Kind != NoteKind.Footnote || Collected(document.Notes.FootnoteSettings) ? null : stories.Compose(builder.Notes(id, notes), width);
                noteStories[(id, width)] = story;
                return story;
            },
            Notice = (text, width) =>
            {
                if (notices.TryGetValue((text, width), out var notice)) return notice;
                notice = Notice(document, notes, text, width);
                notices[(text, width)] = notice;
                return notice;
            },
            Separator = document.Notes.FootnoteSeparator,
            PageSeparator = name => document.Styles.Page.Find(name)?.FootnoteSeparator,
            FootnoteMaximumHeight = name => document.Styles.Page.Find(name)?.FootnoteMaximumHeight.ToPoints() ?? 0,
            Usage = name => document.Styles.Page.Find(name)?.Usage ?? PageUsage.All,
            FootnotesBelowText = document.Notes.FootnoteSettings.Placement == NotePlacement.BelowText,
            ContinuationForward = document.Notes.FootnoteSettings.ContinuationForward,
            ContinuationBackward = document.Notes.FootnoteSettings.ContinuationBackward,
            Objects = objects,
            PageObjects = number => [.. pageObjects.Where(item => ((PageAnchor)item.Anchor).PageNumber == number)],
            PerPage = (entry, number, value) => builder.PerPage(entry, number, value, objects.Context),
            PageCount = Text(count),
            PageNumber = (style, number) => numbers.Render(numbers.FormatOf(document.Styles, style), number),
        };
    }

    private bool Synchronize(StyleSheet sheet)
    {
        if (ReferenceEquals(_styles.Sheet, sheet) && _styles.Version == sheet.Version) return true;
        Invalidate();
        _styles = (sheet, sheet.Version);
        return false;
    }

    private PageGeometry Geometry(StyleSheet sheet, string name)
    {
        if (_geometries.TryGetValue(name, out var geometry)) return geometry;
        geometry = geometries.Of(sheet, name);
        _geometries[name] = geometry;
        return geometry;
    }

    private List<FlowItem> Flow(TextDocument document, string count, IReadOnlyDictionary<string, int>? onPage, out FlowContext notes, out IObjectStories objects)
    {
        var numbers = builder.Number(document, onPage);
        objects = objectStories.Create(builder, new FlowContext(document, StoryKind.Body, null, true, builder.Lists(document, document.Body), numbers) { PageCount = count });
        var context = objects.Context;
        var flow = builder.Build(document.Body, context).ToList();
        notes = context with { Lists = new Dictionary<string, ListPlacement?>() };
        if (Collected(document.Notes.FootnoteSettings))
            foreach (var id in numbers.AtDocumentEnd(numbers.Footnotes)) flow.AddRange(builder.Notes(id, notes));
        var endnotes = numbers.AtDocumentEnd(numbers.Endnotes).ToList();
        if (endnotes.Count > 0)
        {
            if (!document.Notes.ContinuousEndnotes) flow.Add(new EndnotesItem(document.Styles.Page.Find(DefaultStyleNames.Endnote)?.Name));
            foreach (var id in endnotes) flow.AddRange(builder.Notes(id, notes));
        }
        return flow;
    }

    private bool Collected(NoteSettings footnotes) => footnotes.Placement is NotePlacement.SectionEnd or NotePlacement.DocumentEnd;

    private ComposedStory Notice(TextDocument document, FlowContext notes, string text, double width) =>
        stories.Compose(builder.Build(new BlockContainer([new ParagraphBlock(NoticeParagraph, text, NoticeStyle(document))]), notes with
        {
            Story = StoryKind.Footnote,
            StoryId = null,
            Sections = false,
            DefaultStyle = document.Notes.FootnoteSettings.ParagraphStyleName,
        }), width);

    private string NoticeStyle(TextDocument document) =>
        document.Styles.Paragraph.Find(DefaultStyleNames.FootnoteContinuation) is not null ? DefaultStyleNames.FootnoteContinuation
        : document.Notes.FootnoteSettings.ParagraphStyleName ?? DefaultStyleNames.Footnote;

    private const string NoticeParagraph = PulseOffice.Documents.Layout.Queries.LayoutParagraphs.ContinuationNotice;

    private sealed class SuffixProbe : IConvergenceProbe
    {
        private readonly DocumentLayout _previous;
        private readonly int _unchangedFrom;
        private readonly int _shift;
        private readonly Dictionary<PageStart, int> _starts = [];

        private readonly bool _stable;

        public SuffixProbe(DocumentLayout previous, int unchangedFrom, int shift, bool stable)
        {
            _stable = stable;
            _previous = previous;
            _unchangedFrom = unchangedFrom;
            _shift = shift;
            for (var i = 0; i < previous.Pages.Count; i++) _starts.TryAdd(previous.Pages[i].Start, i);
        }

        public IReadOnlyList<PageBox>? Remainder(int pageIndex, PageStart start)
        {
            if (start.FlowIndex < _unchangedFrom) return null;
            if (!_starts.TryGetValue(start with { FlowIndex = start.FlowIndex - _shift }, out var oldIndex)) return null;
            if (!_stable && oldIndex != pageIndex) return null;
            var pages = new List<PageBox>();
            for (var i = oldIndex; i < _previous.Pages.Count; i++)
            {
                var page = _previous.Pages[i];
                pages.Add(page.Renumbered(pageIndex + i - oldIndex, page.Start with { FlowIndex = page.Start.FlowIndex + _shift }));
            }
            return pages;
        }
    }
}
