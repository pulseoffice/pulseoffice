using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Foundation.Units;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Pages;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Documents.UI.Commands;

public sealed class FolioSectionCommands(IActiveFolioContext context, ISectionEditing sections, IFolioForms forms, ITextCatalog texts,
    PulseOffice.Documents.Protection.IProtectionKeys keys, PulseOffice.UI.Controls.Services.IStatusBarService status,
    IColumnLayoutEditors columns, IListPanels panels, IFolioColumnLayouts layouts, IPageTextWidth pages) : FolioCommandSet(context)
{
    public const string PageKey = "sections";

    private IListPanelSource? _source;

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Structure("folio.insert.section") with { Surface = CommandSurface.Advanced, Execute = (_, ct) => InsertAsync(ct) },
        Editing("folio.format.sections") with
        {
            Surface = CommandSurface.Advanced,
            EnabledWhen = _ => Editor is { } editor && !editor.Gate.ContentLocked() && sections.Sections(editor.Document).Count > 0,
            Execute = (_, _) =>
            {
                panels.Show(PageKey, () => Source);
                return Task.CompletedTask;
            },
        },
    ];

    private double TextWidth(TextDocument document, string paragraphId) =>
        Math.Max(1, new Twip(pages.PageAt(document, paragraphId)).ToCentimeters());

    private readonly ColorFieldValue _colors = new();

    private string Lead(SectionBlock section, string fallback) =>
        section.Content.Blocks.FirstOrDefault(block => block is ParagraphBlock) is ParagraphBlock paragraph ? paragraph.Id : fallback;

    private IReadOnlyList<FormField> Fields(SectionSettings settings, double textWidth, bool documentCollects)
    {
        var columnsTitle = texts["folio.page.tab.columns"];
        var protection = texts["folio.section.group.protection"];
        return
        [
            new TextField("name", texts["folio.section.name"], settings.Name),
            new ColumnLayoutField("columnLayout", columnsTitle, layouts.Layout(settings.Columns, textWidth), "cm", columns)
            {
                Section = columnsTitle,
            },
            new CheckField("balanced", texts["folio.section.balanced"], settings.Columns.Balanced) { Section = columnsTitle },
            new NumberField("indentLeft", texts["folio.section.indentBefore"], Math.Round(settings.IndentLeft.ToCentimeters(), 2), 0, 50, 0.1) { Unit = "cm", Section = texts["folio.section.group.indents"] },
            new NumberField("indentRight", texts["folio.section.indentAfter"], Math.Round(settings.IndentRight.ToCentimeters(), 2), 0, 50, 0.1) { Unit = "cm", Section = texts["folio.section.group.indents"] },
            new CheckField("protected", texts["folio.section.protected"], settings.Protected) { Section = protection },
            new TextField("password", texts["folio.section.password"], string.Empty, texts["folio.section.password.placeholder"])
            {
                Secret = true,
                Section = protection,
                ShownWhen = values => values.Flag("protected"),
            },
            new CheckField("hidden", texts["folio.section.hidden"], settings.Hidden) { Section = protection },
            new ColorField("background", texts["folio.section.background"], _colors.Hex(settings.Background)) { Section = texts["folio.section.group.background"] },
            new CheckField("collectEndnotes", texts["folio.section.collectEndnotes"], settings.CollectsEndnotes ?? documentCollects) { Section = texts["folio.section.group.notes"] },
        ];
    }

    private SectionSettings Read(IReadOnlyDictionary<string, object> values, string fallback, bool documentCollects, byte[]? previous = null, SectionColumns? before = null)
    {
        var layout = values.TryGetValue("columnLayout", out var chosen) && chosen is ColumnLayout picked ? picked : new ColumnLayout(1, 1.25, false);
        var balanced = values.Flag("balanced");
        var sectionColumns = layouts.Columns(layout, balanced, before ?? SectionColumns.Single);
        return new SectionSettings(values.Text("name").Trim() is { Length: > 0 } name ? name : fallback, sectionColumns, values.Flag("protected"), values.Flag("hidden"))
        {
            ProtectionKey = values.Text("password") is { Length: > 0 } password ? keys.Digest(password) : previous,
            CollectsEndnotes = values.Flag("collectEndnotes") == documentCollects ? null : !documentCollects,
            IndentLeft = Twip.FromCentimeters(Math.Max(0, values.Number("indentLeft", 0))),
            IndentRight = Twip.FromCentimeters(Math.Max(0, values.Number("indentRight", 0))),
            Background = _colors.Argb(values.Text("background")),
        };
    }

    private async Task InsertAsync(CancellationToken ct)
    {
        if (Editor is not { } editor) return;
        var name = texts.Format("folio.section.default", sections.Sections(editor.Document).Count + 1);
        var initial = new SectionSettings(name, new SectionColumns(2, Twip.FromCentimeters(1.25)), false, false);
        if (await forms.AskAsync("command.folio.insert.section.title", "folio.section.explanation", Fields(initial, TextWidth(editor.Document, editor.Caret.ParagraphId), Collects(editor.Document)), ct).ConfigureAwait(true) is not { } values) return;
        var settings = Read(values, name, Collects(editor.Document));
        editor.Change(() => sections.Wrap(editor.Document, editor.History, editor.ParagraphRange(), settings));
    }

    public IListPanelSource Source => _source ??= new Panels.FolioSectionSource(Context, this, texts);

    public async Task EditAsync(FolioEditor editor, string sectionId, CancellationToken ct)
    {
        if (sections.Sections(editor.Document).FirstOrDefault(candidate => candidate.Id == sectionId) is not { } section) return;
        var fields = new List<FormField>();
        if (section.ProtectionKey is not null)
            fields.Add(new TextField("unlock", texts["folio.section.unlockField"], string.Empty) { Secret = true, Section = texts["folio.section.group.unlock"] });
        fields.AddRange(Fields(new SectionSettings(section.Name, section.Columns, section.Protected, section.Hidden) { CollectsEndnotes = section.CollectsEndnotes, IndentLeft = section.IndentLeft, IndentRight = section.IndentRight, Background = section.Background },
            TextWidth(editor.Document, Lead(section, editor.Caret.ParagraphId)), Collects(editor.Document)));
        if (await forms.AskAsync("command.folio.format.sections.title", "folio.section.explanation", fields, ct).ConfigureAwait(true) is not { } values) return;
        var before = new SectionSettings(section.Name, section.Columns, section.Protected, section.Hidden) { ProtectionKey = section.ProtectionKey, CollectsEndnotes = section.CollectsEndnotes, IndentLeft = section.IndentLeft, IndentRight = section.IndentRight, Background = section.Background };
        var after = Read(values, section.Name, Collects(editor.Document), section.ProtectionKey, before: section.Columns);
        if (Same(before, after) || !Unlocked(section, values.Text("unlock"))) return;
        editor.Change(() => sections.Change(editor.Document, editor.History, section.Id, after));
    }

    public async Task RemoveAsync(FolioEditor editor, string sectionId, CancellationToken ct)
    {
        if (sections.Sections(editor.Document).FirstOrDefault(candidate => candidate.Id == sectionId) is not { } section) return;
        var password = string.Empty;
        if (section.ProtectionKey is not null)
        {
            if (await forms.AskAsync("command.folio.format.sections.title", "folio.section.explanation",
                [new TextField("unlock", texts["folio.section.unlockField"], string.Empty) { Secret = true }], ct).ConfigureAwait(true) is not { } values) return;
            password = values.Text("unlock");
        }
        if (!Unlocked(section, password)) return;
        editor.Change(() => sections.Unwrap(editor.Document, editor.History, section.Id));
    }

    public IReadOnlyList<SectionBlock> All(FolioEditor editor) => sections.Sections(editor.Document);

    public string LeadParagraph(SectionBlock section, string fallback) => Lead(section, fallback);

    private bool Unlocked(SectionBlock section, string password)
    {
        if (section.ProtectionKey is not { } key || keys.Matches(key, password)) return true;
        status.Report(texts["protect.wrongPassword"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error);
        return false;
    }

    private bool Collects(TextDocument document) => document.Notes.EndnoteSettings.Placement == NotePlacement.SectionEnd;

    private bool Same(SectionSettings before, SectionSettings after) =>
        before.Name == after.Name && before.Columns == after.Columns && before.Protected == after.Protected && before.Hidden == after.Hidden
        && before.CollectsEndnotes == after.CollectsEndnotes && before.Background == after.Background
        && Math.Abs(before.IndentLeft.ToCentimeters() - after.IndentLeft.ToCentimeters()) < 0.006
        && Math.Abs(before.IndentRight.ToCentimeters() - after.IndentRight.ToCentimeters()) < 0.006
        && ReferenceEquals(before.ProtectionKey, after.ProtectionKey);
}
