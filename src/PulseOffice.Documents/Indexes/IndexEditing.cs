using System.Globalization;
using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Indexes;

public interface IIndexStyles
{
    string Heading(IndexKind kind);

    string Entry(IndexKind kind, int level);

    string Heading(IndexDefinition definition);

    string Entry(IndexDefinition definition, int level);

    string SectionName(IndexKind kind);
}

public sealed class IndexStyles : IIndexStyles
{
    public string Heading(IndexKind kind) => kind switch
    {
        IndexKind.Contents => DefaultStyleNames.ContentsHeading,
        IndexKind.Alphabetical => DefaultStyleNames.IndexHeading,
        IndexKind.Illustrations => DefaultStyleNames.IllustrationIndexHeading,
        IndexKind.Tables => DefaultStyleNames.TableIndexHeading,
        IndexKind.Bibliography => DefaultStyleNames.BibliographyHeading,
        IndexKind.Objects => DefaultStyleNames.ObjectIndexHeading,
        _ => DefaultStyleNames.UserIndexHeading,
    };

    public string Entry(IndexKind kind, int level) => kind switch
    {
        IndexKind.Contents => DefaultStyleNames.ContentsLevel(Math.Clamp(level, 1, 10)),
        IndexKind.Alphabetical => level == 0 ? DefaultStyleNames.IndexSeparator : DefaultStyleNames.IndexLevel(Math.Clamp(level, 1, 3)),
        IndexKind.Illustrations => DefaultStyleNames.IllustrationIndex1,
        IndexKind.Tables => DefaultStyleNames.TableIndex1,
        IndexKind.Bibliography => DefaultStyleNames.Bibliography1,
        IndexKind.Objects => DefaultStyleNames.ObjectIndex1,
        _ => DefaultStyleNames.UserIndexLevel(Math.Clamp(level, 1, 10)),
    };

    public string Heading(IndexDefinition definition) => definition.LevelStyles.Heading ?? Heading(definition.Kind);

    public string Entry(IndexDefinition definition, int level) => definition.LevelStyles.Entry(level) ?? Entry(definition.Kind, level);

    public string SectionName(IndexKind kind) => kind switch
    {
        IndexKind.Contents => "Table of Contents",
        IndexKind.Alphabetical => "Alphabetical Index",
        IndexKind.Illustrations => "Illustration Index",
        IndexKind.Tables => "Index of Tables",
        IndexKind.Bibliography => "Bibliography",
        IndexKind.Objects => "Table of Objects",
        _ => "User-Defined",
    };
}

public interface IIndexComposer
{
    IReadOnlyList<Block> Compose(TextDocument document, IndexDefinition definition, IFieldLayoutFacts facts, EditRecorder recorder);
}

public sealed class IndexComposer(IEnumerable<IIndexEntrySource> sources, IIndexStyles styles, Fields.IReferenceTargets targets, Styles.IStyleResolver resolver, IDefaultStyleProvision provision) : IIndexComposer
{
    private readonly IReadOnlyDictionary<IndexKind, IIndexEntrySource> _sources =
        sources.SelectMany(source => source.Kinds.Select(kind => (kind, source))).ToDictionary(pair => pair.kind, pair => pair.source);

    public IReadOnlyList<Block> Compose(TextDocument document, IndexDefinition definition, IFieldLayoutFacts facts, EditRecorder recorder)
    {
        var blocks = new List<Block>();
        if (definition.Title.Length > 0)
            blocks.Add(new ParagraphBlock(document.NextId("p"), definition.Title, styles.Heading(definition)));
        foreach (var entry in _sources[definition.Kind].Collect(document, definition))
            blocks.Add(Paragraph(document, definition, Linked(document, definition, entry, recorder), facts));
        if (blocks.Count == 0) blocks.Add(new ParagraphBlock(document.NextId("p"), string.Empty, styles.Entry(definition, 1)));
        var paragraphs = blocks.OfType<ParagraphBlock>().ToList();
        provision.Ensure(document, recorder,
            paragraphs.Select(paragraph => paragraph.Content.StyleName).OfType<string>(),
            paragraphs.SelectMany(paragraph => paragraph.Content.Runs).Select(run => run.StyleName).OfType<string>());
        return blocks;
    }

    private IndexEntry Linked(TextDocument document, IndexDefinition definition, IndexEntry entry, EditRecorder recorder) =>
        definition.Hyperlinks && entry.HeadingId is { } heading
            ? entry with { Link = "#" + targets.Prepare(document, recorder, new Fields.ReferenceTarget(Fields.ReferenceTargetKind.Headings, heading, entry.Text)) }
            : entry;

    private ParagraphBlock Paragraph(TextDocument document, IndexDefinition definition, IndexEntry entry, IFieldLayoutFacts facts)
    {
        var runs = new List<TextRun>();
        var link = definition.Hyperlinks && entry.Link is { } target ? target : null;
        var prefix = entry.Prefix ?? (definition.Kind == IndexKind.Contents && entry.HeadingId is { } heading && facts.ListLabel(heading)?.Trim() is { Length: > 0 } label ? label : null);
        if (prefix is not null) runs.Add(new TextRun(prefix + " "));
        runs.Add(new TextRun(entry.Text) { Hyperlink = link, StyleName = link is null ? null : DefaultStyleNames.IndexLink });
        if (definition.PageNumbers && entry.ParagraphIds.Count > 0)
        {
            var alphabetical = definition.Kind is IndexKind.Alphabetical;
            runs.Add(new TextRun(alphabetical ? ", " : "\t"));
            var pages = entry.ParagraphIds.Select(id => (Page: facts.PageOf(id) ?? "?", Id: id))
                .GroupBy(page => page.Page, StringComparer.Ordinal)
                .Select(group => (Page: group.Key, Bold: group.Any(page => entry.MainParagraphs.Contains(page.Id)), Italic: group.Any(page => entry.ItalicParagraphs.Contains(page.Id))))
                .ToList();
            for (var index = 0; index < pages.Count; index++)
            {
                if (index > 0) runs.Add(new TextRun(", "));
                runs.Add(new TextRun(pages[index].Page) { Hyperlink = link, StyleName = link is null ? null : DefaultStyleNames.IndexLink, Bold = pages[index].Bold, Italic = pages[index].Italic });
            }
        }
        foreach (var see in entry.SeeAlso)
            runs.Add(new TextRun(", " + see));
        var content = new TextParagraph(string.Empty) { StyleName = styles.Entry(definition, entry.Level) }.WithRuns(runs);
        if (runs.Any(run => run.Text == "\t")) content = WithPageTab(document, content);
        return new ParagraphBlock(document.NextId("p"), content);
    }

    private TextParagraph WithPageTab(TextDocument document, TextParagraph content)
    {
        var resolved = resolver.ResolveParagraphStyle(document.Styles, content.StyleName).Paragraph;
        if (resolved.TabStops is { Count: > 0 }) return content;
        if ((document.Styles.Page.Find(document.InitialPageStyle) ?? document.Styles.Page.All.FirstOrDefault()) is not { } page) return content;
        var margins = page.BoundMargins;
        var width = page.Width.ToPoints() - margins.Left.ToPoints() - margins.Right.ToPoints() - (resolved.MarginRight ?? 0);
        var position = document.Styles.TabsRelativeToIndent ? width - (resolved.MarginLeft ?? 0) : width;
        return position <= 0 ? content : content with { TabStops = [new TabStop(position) { Alignment = TabAlignment.Right, Leader = TabLeader.Dots }] };
    }
}

public interface IIndexEditing
{
    IReadOnlyList<SectionBlock> Indexes(TextDocument document);

    SectionBlock? Around(TextDocument document, string paragraphId);

    bool CanInsert(TextDocument document, DocumentPosition at);

    DocumentEdit Insert(TextDocument document, UndoStack history, DocumentPosition at, IndexDefinition definition, IFieldLayoutFacts facts);

    DocumentEdit Update(TextDocument document, UndoStack history, IFieldLayoutFacts facts, string? sectionId = null);

    void Refresh(TextDocument document, EditRecorder recorder, IFieldLayoutFacts facts, string? sectionId = null);

    DocumentEdit Change(TextDocument document, UndoStack history, string sectionId, IndexDefinition definition, IFieldLayoutFacts facts);

    DocumentEdit Remove(TextDocument document, UndoStack history, string sectionId);
}

public sealed class IndexEditing(IStoryCatalog stories, IBlockTree tree, IIndexComposer composer, IIndexStyles styles, IDirectDocumentEditor editor) : IIndexEditing
{
    public IReadOnlyList<SectionBlock> Indexes(TextDocument document) =>
        [.. tree.Blocks(document.Body).OfType<SectionBlock>().Where(section => section.IsIndex)];

    public SectionBlock? Around(TextDocument document, string paragraphId) =>
        Indexes(document).FirstOrDefault(section => tree.Paragraphs(section.Content).Any(paragraph => paragraph.Id == paragraphId));

    public bool CanInsert(TextDocument document, DocumentPosition at) =>
        stories.RoleOf(document, at.ParagraphId) == StoryRole.Body;

    public DocumentEdit Insert(TextDocument document, UndoStack history, DocumentPosition at, IndexDefinition definition, IFieldLayoutFacts facts)
    {
        if (!CanInsert(document, at))
            throw new InvalidOperationException($"An index can only be inserted into the document body, not at paragraph '{at.ParagraphId}'.");
        using var transaction = history.BeginTransaction("insert-index");
        var found = stories.Find(document, at.ParagraphId);
        var inside = at.Offset > 0 && at.Offset < found.Paragraph.Length;
        if (inside) editor.SplitParagraph(document, history, at);
        var container = found.Location.Container;
        var index = found.Location.Index + (at.Offset > 0 ? 1 : 0);
        var recorder = new EditRecorder(document, "insert-index").Touch(container);
        var count = Indexes(document).Count(section => section.Index!.Kind == definition.Kind) + 1;
        var composed = composer.Compose(document, definition, facts, recorder);
        if (at.Offset == 0 && StartsPage(found.Paragraph))
        {
            recorder.Touch(found.Paragraph);
            composed = CarryPageStart(found.Paragraph, composed);
            found.Paragraph.Content = found.Paragraph.Content with { PageStyleName = null, PageNumberRestart = null, PageBreakBefore = null };
        }
        var section = new SectionBlock(document.NextId("s"), styles.SectionName(definition.Kind) + count.ToString(CultureInfo.InvariantCulture),
            new BlockContainer(composed))
        {
            Index = definition,
            Protected = true,
        };
        container.Insert(index, section);
        recorder.Record(new BlockRestored(section.Id));
        return recorder.Commit(history);
    }

    public DocumentEdit Update(TextDocument document, UndoStack history, IFieldLayoutFacts facts, string? sectionId = null)
    {
        var recorder = new EditRecorder(document, "update-index");
        Refresh(document, recorder, facts, sectionId);
        return recorder.Commit(history);
    }

    public void Refresh(TextDocument document, EditRecorder recorder, IFieldLayoutFacts facts, string? sectionId = null)
    {
        foreach (var section in Indexes(document).Where(section => sectionId is null || section.Id == sectionId))
        {
            var fresh = CarryPageStart(section.Content.Blocks.FirstOrDefault() as ParagraphBlock, KeepTitle(section, composer.Compose(document, section.Index!, facts, recorder)));
            if (Same(section.Content.Blocks, fresh)) continue;
            recorder.Touch(section.Content);
            section.Content.Replace(fresh);
        }
    }

    public DocumentEdit Change(TextDocument document, UndoStack history, string sectionId, IndexDefinition definition, IFieldLayoutFacts facts)
    {
        var recorder = new EditRecorder(document, "change-index");
        if (Locate(document, sectionId) is not { } location) return recorder.Commit(history);
        var old = (SectionBlock)location.Container[location.Index];
        recorder.Touch(location.Container);
        var section = old.WithContent(new BlockContainer(CarryPageStart(old.Content.Blocks.FirstOrDefault() as ParagraphBlock, composer.Compose(document, definition, facts, recorder))), definition);
        location.Container.RemoveAt(location.Index);
        location.Container.Insert(location.Index, section);
        return recorder.Commit(history);
    }

    public DocumentEdit Remove(TextDocument document, UndoStack history, string sectionId)
    {
        var recorder = new EditRecorder(document, "remove-index");
        if (Locate(document, sectionId) is not { } location) return recorder.Commit(history);
        recorder.Touch(location.Container);
        location.Container.RemoveAt(location.Index);
        if (location.Container.Count == 0) location.Container.Add(new ParagraphBlock(document.NextId("p"), string.Empty, DefaultStyleNames.TextBody));
        return recorder.Commit(history);
    }

    private static bool StartsPage(ParagraphBlock paragraph) =>
        paragraph.Content.PageStyleName is not null || paragraph.Content.PageNumberRestart is not null || paragraph.Content.PageBreakBefore == true;

    private static IReadOnlyList<Block> CarryPageStart(ParagraphBlock? from, IReadOnlyList<Block> fresh)
    {
        if (from is null || !StartsPage(from) || fresh.FirstOrDefault() is not ParagraphBlock first) return fresh;
        first.Content = first.Content with
        {
            PageStyleName = from.Content.PageStyleName,
            PageNumberRestart = from.Content.PageNumberRestart,
            PageBreakBefore = from.Content.PageBreakBefore,
        };
        return fresh;
    }

    private IReadOnlyList<Block> KeepTitle(SectionBlock section, IReadOnlyList<Block> fresh)
    {
        if (section.Index!.Title.Length > 0 || section.Content.Blocks.FirstOrDefault() is not ParagraphBlock { Length: > 0 } title
            || title.StyleName != styles.Heading(section.Index)) return fresh;
        return [title, .. fresh];
    }

    private bool Same(IReadOnlyList<Block> current, IReadOnlyList<Block> fresh) =>
        current.Count == fresh.Count && current.Zip(fresh).All(pair =>
            pair.First is ParagraphBlock a && pair.Second is ParagraphBlock b && a.Content.Runs.SequenceEqual(b.Content.Runs) && a.StyleName == b.StyleName);

    private (BlockContainer Container, int Index)? Locate(TextDocument document, string sectionId) =>
        tree.Locate(document.Body, sectionId) is { Block: SectionBlock } location ? (location.Container, location.Index) : null;
}

public interface IGeneratedRegions
{
    bool Contains(TextDocument document, string paragraphId);
}

public sealed class GeneratedRegions(IBlockTree tree) : IGeneratedRegions
{
    public bool Contains(TextDocument document, string paragraphId)
    {
        if (tree.Locate(document.Body, paragraphId) is not { } location) return false;
        var container = document.Body;
        var nested = new NestedContainers();
        var steps = location.Path.Steps;
        var position = 0;
        while (position < steps.Count)
        {
            var block = container[steps[position++]];
            if (block is SectionBlock { IsIndex: true }) return true;
            if (position == steps.Count) return false;
            var match = block.Accept(nested).FirstOrDefault(inner => inner.Steps.Select((step, i) => position + i < steps.Count && steps[position + i] == step).All(equal => equal));
            if (match is null) return false;
            position += match.Steps.Count;
            container = match.Container;
        }
        return false;
    }
}
