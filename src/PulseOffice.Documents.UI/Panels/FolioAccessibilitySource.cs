using PulseOffice.Document.Commands;
using PulseOffice.Documents.Accessibility;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Documents.UI.Panels;

public sealed class FolioAccessibilitySource(
    IActiveFolioContext context, IAccessibilityAudit audit, IFolioObjectEditing objects, IFolioForms forms, ITextCatalog texts,
    PulseOffice.UI.Controls.Objects.IObjectNames? names = null)
    : FolioListSource(context)
{
    private readonly PulseOffice.UI.Controls.Objects.IObjectNames _names = names ?? new PulseOffice.UI.Controls.Objects.ObjectNames(texts);

    private IReadOnlyList<AccessibilityIssue> _issues = [];

    public override string Name => texts["panel.accessibility.title"];

    public override string EmptyText => texts["folio.accessibility.clean"];

    public override string? Hint => texts["accessibility.panelHint"];

    public override string? DefaultAction => ListPanelActions.Fix;

    public override IReadOnlyList<ListPanelAction> Actions =>
        [new ListPanelAction(ListPanelActions.Fix, "panel.style.edit", texts["listPanel.fix"])];

    protected override IReadOnlyList<ListPanelRow> Rows(FolioEditor editor)
    {
        _issues = audit.Check(editor.Document);
        return [.. _issues.Select((issue, index) => new ListPanelRow(Key(issue, index), Title(issue), Detail(editor, issue) is { Length: > 0 } detail ? Trim(detail) : null)
        {
            CanGoTo = issue.ObjectId is not null || issue.ParagraphId is not null,
        })];
    }

    private string? Detail(FolioEditor editor, AccessibilityIssue issue)
    {
        if (issue is not { Kind: AccessibilityIssueKind.MissingAltText, Detail: null or "", ObjectId: { } id }) return issue.Detail;
        var contents = editor.Document.Objects.All.Select(item => item.Content).OfType<EmbeddedContent>().Select(content => content.Value).ToList();
        return editor.Document.Objects.All.FirstOrDefault(item => item.Id == id)?.Content is EmbeddedContent { Value: var value }
            ? _names.Readable(value, contents) : null;
    }

    protected override bool CanAct(FolioEditor editor, string action, ListPanelRow? row) =>
        !editor.ReadOnly() && Issue(row) is { Kind: AccessibilityIssueKind.MissingTitle or AccessibilityIssueKind.MissingLanguage or AccessibilityIssueKind.MissingAltText };

    protected override async Task ActAsync(FolioEditor editor, string action, ListPanelRow? row, CancellationToken ct)
    {
        if (Issue(row) is not { } issue) return;
        switch (issue.Kind)
        {
            case AccessibilityIssueKind.MissingTitle:
                if (await AskAsync("title", texts["folio.accessibility.fix.title"], ct).ConfigureAwait(true) is { } title)
                    SetProperty(editor, document => document.Properties.Title, (document, value) => document.Properties.Title = value, title);
                break;
            case AccessibilityIssueKind.MissingLanguage:
                if (await AskAsync("language", texts["folio.accessibility.fix.language"], ct).ConfigureAwait(true) is { } language)
                    SetProperty(editor, document => document.Language, (document, value) => document.Language = value, language);
                break;
            case AccessibilityIssueKind.MissingAltText when issue.ObjectId is { } id
                && editor.Document.Objects.Find(id)?.Content is EmbeddedContent { Value: var value }:
                if (await AskAsync("description", texts["folio.accessibility.fix.altText"], ct).ConfigureAwait(true) is { } description)
                    objects.ReplaceContents(editor, new Dictionary<string, PulseOffice.Document.Embedding.EmbeddedObject> { [id] = value with { Description = description } });
                break;
        }
    }

    protected override void GoTo(FolioEditor editor, ListPanelRow row)
    {
        if (Issue(row) is not { } issue) return;
        if (issue.ObjectId is { } id)
        {
            if (Anchor(editor, id) is { } anchor) Reveal(editor, anchor);
            editor.SelectObject(id);
        }
        else if (issue.ParagraphId is { } paragraph) Reveal(editor, paragraph);
    }

    private async Task<string?> AskAsync(string field, string label, CancellationToken ct) =>
        await forms.AskAsync("panel.accessibility.title", "folio.accessibility.fix.explanation", [new TextField(field, label, string.Empty)], ct).ConfigureAwait(true) is { } values
        && values.Text(field).Trim() is { Length: > 0 } text
            ? text
            : null;

    private void SetProperty(FolioEditor editor, Func<TextDocument, string?> read, Action<TextDocument, string?> write, string value)
    {
        var document = editor.Document;
        var before = read(document);
        write(document, value);
        editor.History.Push(new DelegateAction(texts["listPanel.fix"], redo: () => write(document, value), undo: () => write(document, before)));
    }

    private AccessibilityIssue? Issue(ListPanelRow? row)
    {
        if (row is null) return null;
        for (var index = 0; index < _issues.Count; index++)
            if (Key(_issues[index], index) == row.Key) return _issues[index];
        return null;
    }

    private static string Key(AccessibilityIssue issue, int index) => $"{index}:{issue.Kind}:{issue.ObjectId ?? issue.ParagraphId}";

    private static string Trim(string detail) => detail.Length > 90 ? detail[..90] + "…" : detail;

    private string Title(AccessibilityIssue issue)
    {
        var kind = issue.Kind.ToString();
        return texts["folio.accessibility." + char.ToLowerInvariant(kind[0]) + kind[1..]];
    }

    private static string? Anchor(FolioEditor editor, string objectId) =>
        editor.Document.Objects.Find(objectId)?.Anchor switch
        {
            ParagraphAnchor anchor => anchor.ParagraphId,
            CharacterAnchor anchor => anchor.ParagraphId,
            AsCharacterAnchor anchor => anchor.ParagraphId,
            _ => null,
        };
}
