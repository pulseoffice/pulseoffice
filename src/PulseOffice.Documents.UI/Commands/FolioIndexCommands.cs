using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Fields;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioIndexCommands(
    IActiveFolioContext context,
    IFolioForms forms,
    ITabbedForms tabbed,
    ITextCatalog texts,
    IIndexEditing indexes,
    IFolioFieldRefresh refresh,
    IReferenceTargets targets,
    BibliographyFieldNames bibliography,
    ISidePanelHost panel,
    PulseOffice.Documents.UI.Rendering.IFolioViewMarks marks,
    PulseOffice.Documents.UI.Indexes.IFolioIndexGallery gallery,
    PulseOffice.Documents.UI.Indexes.IFolioIndexEntries entries,
    PulseOffice.UI.Controls.Services.IStatusBarService status,
    PulseOffice.Documents.UI.Indexes.IFolioIndexStyleCandidates candidates,
    IListPanels lists,
    ISectionEditing? sectionEditing = null,
    PulseOffice.Platform.IFileDialogService? files = null,
    IIndexMarking? marking = null,
    PulseOffice.Formats.ITextDocumentFormatRegistry? formats = null) : FolioCommandSet(context)
{
    private readonly ColorFieldValue _colors = new();

    private sealed record IndexLayout(SectionColumns Columns, uint? Background);

    private IListPanelSource? _bibliography;

    public const string NavigatorPage = "navigator";

    private readonly IReadOnlyList<CaptionDisplay> _captions = Enum.GetValues<CaptionDisplay>();

    private readonly IReadOnlyList<(IndexObjectSources Source, string Key)> _objectSources =
    [
        (IndexObjectSources.Charts, "charts"), (IndexObjectSources.Formulas, "formulas"), (IndexObjectSources.Drawings, "drawings"),
        (IndexObjectSources.Spreadsheets, "spreadsheets"), (IndexObjectSources.Other, "other"),
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Action(Indexing("folio.insert.tableOfContents"), editor => Insert(editor, Defaults(IndexKind.Contents, editor))),
        Indexing("folio.insert.index") with { Execute = (_, ct) => InsertIndexAsync(ct) },
        Editing("folio.index.edit") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Around(editor) is not null,
            Execute = (_, ct) => EditIndexAsync(ct),
        },
        Action(Editing("folio.index.update") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Around(editor) is not null,
        }, editor => refresh.UpdateIndexes(editor, Around(editor)!.Id)),
        Action(Editing("folio.tools.updateIndexes") with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && indexes.Indexes(editor.Document).Count > 0,
        }, editor => refresh.UpdateIndexes(editor)),
        Action(Editing("folio.index.remove") with
        {
            Irreversible = true,
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && Around(editor) is not null,
        }, editor =>
        {
            var section = Around(editor)!;
            var after = NextParagraph(editor, section);
            editor.Change(() => indexes.Remove(editor.Document, editor.History, section.Id));
            if (after is not null) editor.PlaceCaret(new DocumentPosition(after, 0), false);
        }),
        Editing("folio.insert.indexEntry") with { Execute = (_, _) => IndexEntryAsync() },
        Editing("folio.index.editEntry") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && EntryAt(editor) is not null,
            Execute = (_, ct) => EditEntryAsync(ct),
        },
        Editing("folio.index.concordance") with { Surface = CommandSurface.Advanced, ReachesOutsideDocument = true, Execute = (_, ct) => ConcordanceAsync(ct) },
        Editing("folio.insert.bibliographyEntry") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => CitationAsync(ct) },
        Editing("folio.edit.citation") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && editor.EffectiveRun().Field == TextFieldKind.Citation,
            Execute = (_, ct) => EditCitationAsync(ct),
        },
        Editing("folio.tools.bibliography") with { Surface = CommandSurface.Advanced, Execute = (_, _) =>
            {
                lists.Show(BibliographyPage, () => Bibliography);
                return Task.CompletedTask;
            },
        },
        Viewing("folio.view.fieldShadings") with
        {
            DefaultGesture = "Ctrl+F8",
            CheckedWhen = _ => marks.FieldShadings,
            Execute = (_, _) =>
            {
                marks.FieldShadings = !marks.FieldShadings;
                return Task.CompletedTask;
            },
        },
        Viewing("folio.view.navigator") with
        {
            DefaultGesture = "F5",
            Execute = (_, _) =>
            {
                panel.Show(NavigatorPage);
                return Task.CompletedTask;
            },
        },
    ];

    private SectionBlock? Around(FolioEditor editor)
    {
        try
        {
            return indexes.Around(editor.Document, editor.Caret.ParagraphId);
        }
        catch (KeyNotFoundException)
        {
            return null;
        }
    }

    private string? NextParagraph(FolioEditor editor, SectionBlock section)
    {
        var body = editor.Document.Body;
        var index = body.IndexOf(section);
        return index >= 0 && index + 1 < body.Count && body[index + 1] is ParagraphBlock next ? next.Id
            : index > 0 && body[index - 1] is ParagraphBlock previous ? previous.Id : null;
    }

    private string Kind(IndexKind kind) => texts["folio.index.kind." + kind.ToString().ToLowerInvariant()];

    private string DocumentKind(IndexKind kind, FolioEditor editor) =>
        texts.In(UiLanguages.FromCulture(editor.Services.Cultures.For(editor.Document.Language)), "folio.index.kind." + kind.ToString().ToLowerInvariant());

    private IndexDefinition Defaults(IndexKind kind, FolioEditor editor) => new(kind)
    {
        Title = DocumentKind(kind, editor),
        Levels = kind == IndexKind.Contents ? 10 : 1,
        Sequence = kind switch
        {
            IndexKind.Illustrations => targets.Sequences(editor.Document).FirstOrDefault(sequence => !IsTable(sequence)) ?? "Figure",
            IndexKind.Tables => targets.Sequences(editor.Document).FirstOrDefault(IsTable) ?? "Table",
            _ => null,
        },
        Hyperlinks = kind == IndexKind.Contents,
        PageNumbers = kind != IndexKind.Bibliography,
        UserName = kind == IndexKind.User ? "User-Defined" : null,
        SortByPosition = kind != IndexKind.Bibliography,
    };

    private bool IsTable(string sequence) => sequence is "Table" or "Tabella" or "Tabelle" or "Tabla" or "Tableau";

    private CommandDefinition Indexing(string id) =>
        Editing(id) with
        {
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && indexes.CanInsert(editor.Document, editor.Caret),
            UnavailableReasonKeyWhen = _ => Editor is { } editor && !indexes.CanInsert(editor.Document, editor.Caret) ? "folio.insert.index.bodyOnly" : null,
        };

    private void Insert(FolioEditor editor, IndexDefinition definition, IndexLayout? layout = null)
    {
        if (editor.RefusesEdit() || !indexes.CanInsert(editor.Document, editor.Caret)) return;
        var at = editor.Caret;
        using (editor.History.BeginTransaction("insert-index"))
        {
            var before = sectionEditing?.Sections(editor.Document).Select(section => section.Id).ToHashSet(StringComparer.Ordinal) ?? [];
            editor.Change(() => indexes.Insert(editor.Document, editor.History, at, definition, refresh.Facts(editor)));
            if (layout is not null && sectionEditing?.Sections(editor.Document).FirstOrDefault(section => section.IsIndex && !before.Contains(section.Id)) is { } inserted)
                Arrange(editor, inserted.Id, layout);
            refresh.UpdateIndexes(editor);
        }
    }

    private async Task InsertIndexAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        if (await gallery.AskAsync(ct).ConfigureAwait(true) is not { } pick || Editor is not { } target) return;
        if (pick.Customize && Around(target) is { Index: { } current } section && current.Kind == pick.Preset.Kind)
        {
            if (await SettingsAsync(target, current, Layout(section), "command.folio.index.edit.title", ct).ConfigureAwait(true) is not { } edited || Editor is not { } owner) return;
            Change(owner, section, edited.Definition, edited.Layout);
            return;
        }
        var chosen = pick.Preset.Apply(Defaults(pick.Preset.Kind, target));
        IndexLayout? layout = null;
        if (pick.Customize)
        {
            if (await SettingsAsync(target, chosen, new IndexLayout(SectionColumns.Single, null), "command.folio.insert.index.title", ct).ConfigureAwait(true) is not { } custom) return;
            chosen = custom.Definition;
            layout = custom.Layout;
        }
        Insert(target, chosen, layout);
    }

    private async Task EditIndexAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || Around(editor) is not { Index: { } current } section) return;
        if (await SettingsAsync(editor, current, Layout(section), "command.folio.index.edit.title", ct).ConfigureAwait(true) is not { } edited) return;
        Change(editor, section, edited.Definition, edited.Layout);
    }

    private IndexLayout Layout(SectionBlock section) => new(section.Columns, section.Background);

    private void Change(FolioEditor editor, SectionBlock section, IndexDefinition definition, IndexLayout layout)
    {
        using (editor.History.BeginTransaction("change-index"))
        {
            editor.Change(() => indexes.Change(editor.Document, editor.History, section.Id, definition, refresh.Facts(editor)));
            Arrange(editor, section.Id, layout);
            refresh.UpdateIndexes(editor, section.Id);
        }
    }

    private void Arrange(FolioEditor editor, string sectionId, IndexLayout layout)
    {
        if (sectionEditing?.Sections(editor.Document).FirstOrDefault(candidate => candidate.Id == sectionId) is not { } section) return;
        if (section.Columns == layout.Columns && section.Background == layout.Background) return;
        var settings = new SectionSettings(section.Name, layout.Columns, section.Protected, section.Hidden)
        {
            ProtectionKey = section.ProtectionKey,
            CollectsEndnotes = section.CollectsEndnotes,
            IndentLeft = section.IndentLeft,
            IndentRight = section.IndentRight,
            Background = layout.Background,
        };
        editor.Change(() => sectionEditing.Change(editor.Document, editor.History, section.Id, settings));
    }

    private async Task<(IndexDefinition Definition, IndexLayout Layout)?> SettingsAsync(FolioEditor editor, IndexDefinition current, IndexLayout layout, string titleKey, CancellationToken ct)
    {
        var general = new List<FormField>
        {
            new TextField("title", texts["folio.index.title"], current.Title),
            new CheckField("pages", texts["folio.index.pages"], current.PageNumbers),
            new CheckField("links", texts["folio.index.links"], current.Hyperlinks),
        };
        var specific = new List<FormField>();
        var sequences = targets.Sequences(editor.Document).ToList();
        switch (current.Kind)
        {
            case IndexKind.Contents:
                specific.Add(new NumberField("firstLevel", texts["folio.index.firstLevel"], current.FirstLevel, 1, 10) { Integer = true });
                specific.Add(new NumberField("levels", texts["folio.index.levels"], current.Levels, 1, 10) { Integer = true });
                specific.Add(new CheckField("outline", texts["folio.index.outline"], current.FromOutline));
                specific.Add(new CheckField("marks", texts["folio.index.marks"], current.FromMarks));
                break;
            case IndexKind.Alphabetical:
                specific.Add(new CheckField("letters", texts["folio.index.letters"], current.LetterSeparators));
                specific.Add(new CheckField("combine", texts["folio.index.combine"], current.CombineEntries));
                specific.Add(new CheckField("case", texts["folio.index.case"], current.CaseSensitive));
                break;
            case IndexKind.Illustrations or IndexKind.Tables:
                if (current.Sequence is { } sequence && !sequences.Contains(sequence)) sequences.Insert(0, sequence);
                if (sequences.Count == 0) sequences.Add(current.Kind == IndexKind.Tables ? "Table" : "Figure");
                specific.Add(new ChoiceField("sequence", texts["folio.index.sequence"], sequences, Math.Max(0, sequences.IndexOf(current.Sequence ?? sequences[0]))));
                specific.Add(new ChoiceField("display", texts["folio.index.display"], [.. _captions.Select(display => texts["folio.index.display." + display.ToString().ToLowerInvariant()])], _captions.ToList().IndexOf(current.Captions)));
                break;
            case IndexKind.Bibliography:
                specific.Add(new CheckField("order", texts["folio.index.byPosition"], current.SortByPosition));
                break;
            case IndexKind.Objects:
                specific.AddRange(_objectSources.Select(entry => (FormField)new CheckField("objects." + entry.Key, texts["folio.index.objects." + entry.Key], current.ObjectSources.HasFlag(entry.Source))));
                break;
            case IndexKind.User:
                specific.Add(new TextField("name", texts["folio.index.userName"], current.UserName ?? "User-Defined"));
                specific.Add(new CheckField("order", texts["folio.index.byPosition"], current.SortByPosition));
                break;
        }
        var tabs = new List<FormTab> { new(texts["folio.index.tab.general"], texts["folio.index.general.explanation"], general) };
        if (specific.Count > 0) tabs.Add(new(Kind(current.Kind), texts["folio.index.specific.explanation"], specific));
        List<PulseOffice.Documents.Styles.ParagraphStyle> styles = current.Kind == IndexKind.Contents ? SourceStyleCandidates(editor, current) : [];
        List<PulseOffice.Documents.Styles.ParagraphStyle> others = current.Kind == IndexKind.Contents ? [.. candidates.Others(editor.Document, current.SourceStyles)] : [];
        if (styles.Count > 0 || others.Count > 0)
            tabs.Add(new(texts["folio.index.tab.styles"], texts["folio.index.styles.explanation"], StyleFields(styles, others, current)));
        if (sectionEditing is not null)
        {
            tabs.Add(new(texts["folio.index.tab.columns"], texts["folio.index.columns.explanation"],
            [
                new NumberField("columns", texts["folio.index.columns.count"], layout.Columns.Count, 1, 10) { Integer = true },
                new NumberField("columnGap", texts["folio.index.columns.gap"], Math.Round(layout.Columns.Gap.ToCentimeters(), 2), 0, 10, 0.1) { Unit = "cm" },
                new CheckField("columnSeparator", texts["folio.index.columns.separator"], layout.Columns.Separator),
            ]));
            tabs.Add(new(texts["folio.index.tab.background"], texts["folio.index.background.explanation"],
                [new ColorField("background", texts["folio.index.background"], _colors.Hex(layout.Background))]));
        }
        if (await tabbed.AskAsync(titleKey, tabs, ct, 0, 520).ConfigureAwait(true) is not { } values) return null;
        return (Definition(current, values, sequences, styles, others), sectionEditing is null ? layout : Arranged(layout, values));
    }

    private IndexLayout Arranged(IndexLayout layout, IReadOnlyDictionary<string, object> values)
    {
        var count = Math.Clamp((int)Math.Round(values.Number("columns", layout.Columns.Count)), 1, 10);
        var gap = PulseOffice.Foundation.Units.Twip.FromCentimeters(Math.Max(0, values.Number("columnGap", layout.Columns.Gap.ToCentimeters())));
        var columns = count == layout.Columns.Count && gap == layout.Columns.Gap
            ? layout.Columns
            : layout.Columns with { Count = count, Gap = count > 1 ? gap : PulseOffice.Foundation.Units.Twip.Zero, Spans = [] };
        return new IndexLayout(columns with { Separator = count > 1 && values.Flag("columnSeparator") }, _colors.Argb(values.Text("background")));
    }

    private IndexDefinition Definition(IndexDefinition current, IReadOnlyDictionary<string, object> values, List<string> sequences,
        List<PulseOffice.Documents.Styles.ParagraphStyle> styles, List<PulseOffice.Documents.Styles.ParagraphStyle> others) =>
        current with
        {
            Title = values.Text("title").Trim(),
            PageNumbers = values.Flag("pages"),
            Hyperlinks = values.Flag("links"),
            Levels = current.Kind == IndexKind.Contents ? (int)Math.Round(values.Number("levels", current.Levels)) : current.Levels,
            FirstLevel = current.Kind == IndexKind.Contents ? Math.Min((int)Math.Round(values.Number("firstLevel", current.FirstLevel)), (int)Math.Round(values.Number("levels", current.Levels))) : current.FirstLevel,
            SourceStyles = current.Kind == IndexKind.Contents ? AddedStyle(others, values, SourceStyles(styles, values, current.SourceStyles)) : current.SourceStyles,
            FromOutline = current.Kind != IndexKind.Contents || values.Flag("outline"),
            FromMarks = current.Kind != IndexKind.Contents ? current.FromMarks : values.Flag("marks"),
            LetterSeparators = current.Kind == IndexKind.Alphabetical ? values.Flag("letters") : current.LetterSeparators,
            CombineEntries = current.Kind != IndexKind.Alphabetical || values.Flag("combine"),
            CaseSensitive = current.Kind == IndexKind.Alphabetical && values.Flag("case"),
            Sequence = current.Kind is IndexKind.Illustrations or IndexKind.Tables ? sequences[values.Choice("sequence", sequences.Count)] : current.Sequence,
            Captions = current.Kind is IndexKind.Illustrations or IndexKind.Tables ? _captions[values.Choice("display", _captions.Count)] : current.Captions,
            SortByPosition = current.Kind is IndexKind.Bibliography or IndexKind.User ? values.Flag("order") : current.SortByPosition,
            UserName = current.Kind == IndexKind.User && values.Text("name").Trim() is { Length: > 0 } name ? name : current.UserName,
            ObjectSources = current.Kind == IndexKind.Objects
                ? _objectSources.Where(entry => values.Flag("objects." + entry.Key)).Aggregate(IndexObjectSources.None, (all, entry) => all | entry.Source)
                : current.ObjectSources,
        };

    private List<PulseOffice.Documents.Styles.ParagraphStyle> SourceStyleCandidates(FolioEditor editor, IndexDefinition current) =>
        [.. candidates.Candidates(editor.Document, current.SourceStyles)];

    private List<FormField> StyleFields(List<PulseOffice.Documents.Styles.ParagraphStyle> styles, List<PulseOffice.Documents.Styles.ParagraphStyle> others, IndexDefinition current)
    {
        List<FormField> fields = [.. styles.Select((style, i) => (FormField)new NumberField("style." + i.ToString(System.Globalization.CultureInfo.InvariantCulture), candidates.Title(style), current.SourceStyles.LevelOf(style.Name) ?? 0, 0, 10) { Integer = true })];
        if (others.Count == 0) return fields;
        fields.Add(new ChoiceField("style.add", texts["folio.index.styles.add"], [texts["folio.index.styles.addNone"], .. others.Select(candidates.Title)]));
        fields.Add(new NumberField("style.addLevel", texts["folio.index.styles.addLevel"], 1, 1, 10) { Integer = true });
        return fields;
    }

    private static IndexSourceStyles AddedStyle(List<PulseOffice.Documents.Styles.ParagraphStyle> others, IReadOnlyDictionary<string, object> values, IndexSourceStyles assigned)
    {
        var chosen = others.Count == 0 ? 0 : values.Choice("style.add", others.Count + 1);
        if (chosen <= 0) return assigned;
        var level = (int)Math.Round(values.Number("style.addLevel", 1));
        return level > 0 ? assigned.With(others[chosen - 1].Name, level) : assigned;
    }

    private IndexSourceStyles SourceStyles(List<PulseOffice.Documents.Styles.ParagraphStyle> styles, IReadOnlyDictionary<string, object> values, IndexSourceStyles current)
        => current.Assign(styles.Select((style, i) => new KeyValuePair<string, int>(style.Name,
            (int)Math.Round(values.Number("style." + i.ToString(System.Globalization.CultureInfo.InvariantCulture), current.LevelOf(style.Name) ?? 0)))));

    public const string IndexEntryPage = "indexEntry";

    private Task IndexEntryAsync()
    {
        if (!panel.Pages.Contains(IndexEntryPage))
            panel.Register(new SidePanelPage(IndexEntryPage, () => new PulseOffice.Documents.UI.Indexes.FolioIndexEntryPanel(Context, entries, texts)));
        panel.Show(IndexEntryPage);
        return Task.CompletedTask;
    }

    private async Task ConcordanceAsync(CancellationToken ct)
    {
        if (Editor is null || files is null || marking is null) return;
        var filters = new List<PulseOffice.Platform.FileFilter> { new(texts["folio.index.concordance.text"], ["txt", "sdi", "csv"]) };
        if (formats is not null) filters.AddRange(formats.ReadableFormats.Select(format => new PulseOffice.Platform.FileFilter(format.DisplayName, format.Extensions)));
        await using var chosen = await files.OpenFileAsync(texts["command.folio.index.concordance.title"], filters, ct).ConfigureAwait(true);
        if (chosen is null || Editor is not { } editor) return;
        await using var stream = await chosen.OpenRead(ct).ConfigureAwait(true);
        var copy = new MemoryStream();
        await stream.CopyToAsync(copy, ct).ConfigureAwait(true);
        copy.Position = 0;
        var entries = marking.Parse(ConcordanceText(chosen.Path, copy));
        if (entries.Count == 0)
        {
            status.Report(texts["folio.index.concordance.empty"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Warning);
            return;
        }
        var marked = 0;
        editor.Change(() =>
        {
            var recorder = new EditRecorder(editor.Document, "index-concordance");
            marked = marking.Apply(editor.Document, recorder, entries);
            recorder.Commit(editor.History);
        });
        status.Report(texts.Format("folio.index.concordance.done", marked));
    }

    private string ConcordanceText(string path, MemoryStream content)
    {
        if (Path.GetExtension(path).ToLowerInvariant() is ".txt" or ".sdi" or ".csv" || formats?.Read(path, content).Value is not { } document)
        {
            content.Position = 0;
            return new StreamReader(content).ReadToEnd();
        }
        var lines = document.Body.Blocks.OfType<TableBlock>()
            .SelectMany(table => table.Rows.Select(row => string.Join('\t', row.Cells.Select(cell => string.Join(' ', cell.Content.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text)).Trim()))));
        return string.Join('\n', lines);
    }

    private IndexEntryMark? EntryAt(FolioEditor editor)
    {
        var caret = editor.Caret;
        var paragraph = editor.Services.Stories.Find(editor.Document, caret.ParagraphId).Paragraph;
        return paragraph.Marks.OfType<IndexEntryMark>()
            .Where(mark => Math.Abs(mark.Offset - caret.Offset) <= 1 || editor.HasSelection && mark.Offset >= editor.Selection.Start.Offset && mark.Offset <= editor.Selection.End.Offset)
            .MinBy(mark => Math.Abs(mark.Offset - caret.Offset));
    }

    private async Task EditEntryAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || EntryAt(editor) is not { } mark) return;
        var split = mark.Entry.IndexOf(", ", StringComparison.Ordinal);
        var (key, entry) = split > 0 ? (mark.Entry[..split], mark.Entry[(split + 2)..]) : (string.Empty, mark.Entry);
        var values = await forms.AskAsync("command.folio.index.editEntry.title", "folio.indexEntry.edit.explanation",
        [
            new TextField("entry", texts["folio.indexEntry.entry"], entry),
            new TextField("key", texts["folio.indexEntry.key"], key),
            new CheckField("main", texts["folio.indexEntry.main"], mark.MainEntry),
            new CheckField("italic", texts["folio.indexEntry.italic"], mark.Italic),
            new TextField("see", texts["folio.indexEntry.seeAlso"], mark.SeeAlso ?? string.Empty),
            new CheckField("delete", texts["folio.indexEntry.delete"]),
        ], ct).ConfigureAwait(true);
        if (values is null || Editor is not { } current) return;
        var text = values.Text("entry").Trim();
        var newKey = values.Text("key").Trim();
        var paragraph = current.Services.Stories.Find(current.Document, current.Caret.ParagraphId).Paragraph;
        current.Change(() =>
        {
            var recorder = new EditRecorder(current.Document, "index-entry-edit").Touch(paragraph);
            var marks = paragraph.Marks.Where(existing => !ReferenceEquals(existing, mark)).ToList();
            var see = values.Text("see").Trim();
            if (!values.Flag("delete") && text.Length > 0)
                marks.Add(mark with { Entry = newKey.Length > 0 ? newKey + ", " + text : text, MainEntry = values.Flag("main"), Italic = values.Flag("italic"), SeeAlso = see.Length > 0 ? see : null });
            paragraph.State = paragraph.State with { Marks = marks };
            recorder.Commit(current.History);
        });
    }

    private async Task CitationAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var sources = editor.Document.Bibliography.All.ToList();
        var labels = sources.Select(source => source.Identifier + " — " + source.Value("title")).Append(texts["folio.bibliography.new"]).ToList();
        var values = await forms.AskAsync("command.folio.insert.bibliographyEntry.title", "folio.bibliography.cite.explanation",
            [new ChoiceField("source", texts["folio.bibliography.source"], labels)], ct, 480).ConfigureAwait(true);
        if (values is null) return;
        var choice = values.Choice("source", labels.Count);
        var source = choice < sources.Count ? sources[choice] : await AskSourceAsync(null, ct).ConfigureAwait(true);
        if (source is null) return;
        using (editor.History.BeginTransaction("insert-citation"))
        {
            if (choice >= sources.Count && !Save(editor, null, source)) return;
            editor.InsertAfterSelection((documents, position) =>
                documents.InsertField(editor.Document, editor.History, position, TextFieldKind.Citation, "[" + source.Identifier + "]", source.Identifier), "insert-citation");
        }
    }

    private async Task EditCitationAsync(CancellationToken ct)
    {
        if (Editor is not { } editor || editor.EffectiveRun() is not { Field: TextFieldKind.Citation, FieldArgument: { } identifier }) return;
        var source = editor.Document.Bibliography.All.FirstOrDefault(candidate => candidate.Identifier == identifier);
        if (await AskSourceAsync(source, ct).ConfigureAwait(true) is { } edited) Save(editor, source, edited);
    }

    public const string BibliographyPage = "bibliography";

    public IListPanelSource Bibliography => _bibliography ??= new Panels.FolioBibliographySource(Context, this, texts);

    public async Task EditSourceAsync(FolioEditor editor, string? identifier, CancellationToken ct)
    {
        var current = identifier is null ? null : editor.Document.Bibliography.All.FirstOrDefault(source => source.Identifier == identifier);
        if (await AskSourceAsync(current, ct).ConfigureAwait(true) is { } edited) Save(editor, current, edited);
    }

    public void DeleteSource(FolioEditor editor, string identifier) => Store(editor, identifier, null);

    public void Cite(FolioEditor editor, string identifier) =>
        editor.InsertAfterSelection((documents, position) =>
            documents.InsertField(editor.Document, editor.History, position, TextFieldKind.Citation, "[" + identifier + "]", identifier), "insert-citation");

    public string? FirstCitation(FolioEditor editor, string identifier) =>
        editor.Services.Stories.Paragraphs(editor.Document).FirstOrDefault(paragraph => paragraph.Content.Runs.Any(run => Cites(run, identifier)))?.Id;

    private async Task<BibliographySource?> AskSourceAsync(BibliographySource? current, CancellationToken ct)
    {
        var types = bibliography.Types;
        var main = new List<FormField>
        {
            new TextField("identifier", texts["folio.bibliography.identifier"], current?.Identifier ?? string.Empty),
            new ChoiceField("type", texts["folio.bibliography.type"], [.. types.Select(type => texts["folio.bibliography.type." + type])], Math.Max(0, types.ToList().IndexOf(current?.Type ?? "book"))),
        };
        main.AddRange(new[] { "author", "title", "year", "publisher", "address", "url" }.Select(field => new TextField(field, texts["folio.bibliography.field." + field], current?.Value(field) ?? string.Empty)));
        List<FormField> Fields(Func<string, bool> belongs) => [.. bibliography.All.Where(belongs)
            .Select(field => (FormField)new TextField(field, texts["folio.bibliography.field." + field.Replace("-", string.Empty, StringComparison.Ordinal)], current?.Value(field) ?? string.Empty))];
        var publication = Fields(field => field is "editor" or "edition" or "booktitle" or "journal" or "volume" or "number" or "pages" or "chapter" or "series");
        var custom = Fields(field => field.StartsWith("custom", StringComparison.Ordinal));
        var rest = Fields(field => field is not ("author" or "title" or "year" or "publisher" or "address" or "url") && !publication.Any(item => item.Key == field) && !custom.Any(item => item.Key == field));
        var values = await tabbed.AskAsync("command.folio.tools.bibliography.title",
        [
            new FormTab(texts["folio.bibliography.tab.main"], texts["folio.bibliography.edit.explanation"], main),
            new FormTab(texts["folio.bibliography.tab.publication"], texts["folio.bibliography.edit.explanation"], publication),
            new FormTab(texts["folio.bibliography.tab.more"], texts["folio.bibliography.edit.explanation"], rest),
            new FormTab(texts["folio.bibliography.tab.custom"], texts["folio.bibliography.edit.explanation"], custom),
        ], ct, 0, 560).ConfigureAwait(true);
        if (values is null || values.Text("identifier").Trim() is not { Length: > 0 } identifier) return null;
        var fields = bibliography.All.Select(field => (field, value: values.Text(field).Trim())).Where(pair => pair.value.Length > 0)
            .ToDictionary(pair => pair.field, pair => pair.value, StringComparer.Ordinal);
        return new BibliographySource(identifier, types[values.Choice("type", types.Count)], fields);
    }

    private bool Save(FolioEditor editor, BibliographySource? current, BibliographySource source)
    {
        var renamed = current is not null && current.Identifier != source.Identifier;
        if ((current is null || renamed) && editor.Document.Bibliography.All.Any(other => other.Identifier == source.Identifier))
        {
            status.Report(texts.Format("folio.bibliography.taken", source.Identifier), PulseOffice.UI.Controls.Notifications.NotificationSeverity.Warning);
            return false;
        }
        using var transaction = editor.History.BeginTransaction("bibliography");
        if (renamed) Store(editor, current!.Identifier, null);
        Store(editor, source.Identifier, source);
        if (renamed) Retarget(editor, current!.Identifier, source.Identifier);
        return true;
    }

    private void Retarget(FolioEditor editor, string from, string to)
    {
        var document = editor.Document;
        var citing = editor.Services.Stories.Paragraphs(document)
            .Where(paragraph => paragraph.Content.Runs.Any(run => Cites(run, from)))
            .ToList();
        if (citing.Count == 0) return;
        editor.Change(() =>
        {
            foreach (var paragraph in citing)
                editor.Services.Editor.MapRuns(document, editor.History, DocumentRange.In(paragraph.Id, 0, paragraph.Length), "bibliography",
                    run => Cites(run, from) ? run with { FieldArgument = to } : run);
        });
        refresh.UpdateFields(editor, citing.Select(paragraph => paragraph.Id).ToHashSet(StringComparer.Ordinal));
    }

    private bool Cites(TextRun run, string identifier) => run.Field == TextFieldKind.Citation && run.FieldArgument == identifier;

    private void Store(FolioEditor editor, string identifier, BibliographySource? source)
    {
        var library = editor.Document.Bibliography;
        editor.Change(() =>
        {
            var recorder = new EditRecorder(editor.Document, "bibliography").Touch<BibliographySource>(library, () => library.All, library.Replace);
            if (source is null) library.Remove(identifier);
            else library.Store(source);
            recorder.Commit(editor.History);
        });
    }
}
