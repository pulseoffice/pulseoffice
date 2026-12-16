using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Documents.UI.Panels;

public sealed class FolioAutoTextSource(
    IActiveFolioContext context, IAutoTextLibrary library, IBlockTree tree, IFolioForms forms, IStatusBarService status, ITextCatalog texts)
    : FolioListSource(context)
{
    public override string Name => texts["panel.autoText.title"];

    public override string EmptyText => texts["folio.autotext.none"];

    public override string? Hint => texts["folio.autotext.explanation"];

    public override string? DefaultAction => ListPanelActions.Insert;

    public override IReadOnlyList<ListPanelAction> Actions =>
    [
        new ListPanelAction(ListPanelActions.Insert, "ui.add", texts["folio.autotext.insert"]),
        new ListPanelAction(ListPanelActions.New, "panel.style.new", texts["folio.autotext.new"]) { NeedsRow = false, StartsGroup = true },
        new ListPanelAction(ListPanelActions.Rename, "panel.style.edit", texts["listPanel.rename"]),
        new ListPanelAction(ListPanelActions.Delete, "ui.delete", texts["folio.autotext.delete"]),
    ];

    protected override IReadOnlyList<ListPanelRow> Rows(FolioEditor editor) =>
        [.. library.Entries.Select(entry => new ListPanelRow(entry.Name, entry.Name, Preview(entry.Name)) { Group = entry.Category, CanGoTo = false })];

    protected override bool CanAct(FolioEditor editor, string action, ListPanelRow? row) => action switch
    {
        ListPanelActions.Insert => !editor.ReadOnly(),
        ListPanelActions.New => editor.HasSelection,
        _ => true,
    };

    protected override async Task ActAsync(FolioEditor editor, string action, ListPanelRow? row, CancellationToken ct)
    {
        switch (action)
        {
            case ListPanelActions.Insert when row is not null && library.Load(row.Key) is { } fragment:
                editor.Paste(fragment);
                return;
            case ListPanelActions.New:
                if (await AskAsync(string.Empty, null, ct).ConfigureAwait(true) is not { } created) return;
                if (editor.Copy() is { } selected && library.Save(created.Name, selected, created.Category))
                    status.Report(texts.Format("folio.autotext.saved", created.Name), NotificationSeverity.Success);
                else status.Report(texts["folio.autotext.needSelection"], NotificationSeverity.Warning);
                break;
            case ListPanelActions.Rename when row is not null:
                if (await AskAsync(row.Key, row.Group, ct).ConfigureAwait(true) is not { } renamed) return;
                if (!library.Rename(row.Key, renamed.Name, renamed.Category))
                    status.Report(texts.Format("folio.autotext.taken", renamed.Name), NotificationSeverity.Warning);
                break;
            case ListPanelActions.Delete when row is not null && library.Delete(row.Key):
                status.Report(texts.Format("folio.autotext.deleted", row.Key), NotificationSeverity.Info);
                break;
            default:
                return;
        }
        Raise();
    }

    protected override void GoTo(FolioEditor editor, ListPanelRow row)
    {
    }

    private async Task<AutoTextEntry?> AskAsync(string name, string? category, CancellationToken ct)
    {
        var values = await forms.AskAsync("panel.autoText.title", "folio.autotext.explanation",
        [
            new TextField("name", texts["folio.autotext.name"], name),
            new TextField("category", texts["folio.autotext.category"], category ?? string.Empty),
        ], ct).ConfigureAwait(true);
        return values?.Text("name").Trim() is { Length: > 0 } chosen
            ? new AutoTextEntry(chosen, values.Text("category").Trim() is { Length: > 0 } group ? group : null)
            : null;
    }

    private string? Preview(string name)
    {
        if (library.Load(name) is not { } fragment) return null;
        var text = string.Join(" ", tree.Paragraphs(fragment.Blocks).Take(3).Select(paragraph => paragraph.Text)).Trim();
        return text.Length > 80 ? text[..80] + "…" : text;
    }
}
