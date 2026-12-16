using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Documents.UI.Panels;

public sealed class FolioBibliographySource(IActiveFolioContext context, FolioIndexCommands commands, ITextCatalog texts) : FolioListSource(context)
{
    public override string Name => texts["panel.bibliography.title"];

    public override string EmptyText => texts["folio.bibliography.none"];

    public override string? Hint => texts["folio.bibliography.explanation"];

    public override string? DefaultAction => ListPanelActions.Edit;

    public override IReadOnlyList<ListPanelAction> Actions =>
    [
        new ListPanelAction(ListPanelActions.New, "panel.style.new", texts["folio.bibliography.new"]) { NeedsRow = false },
        new ListPanelAction(ListPanelActions.Edit, "panel.style.edit", texts["listPanel.edit"]),
        new ListPanelAction(ListPanelActions.Insert, "ui.add", texts["folio.bibliography.cite"]),
        new ListPanelAction(ListPanelActions.Delete, "ui.delete", texts["folio.bibliography.delete"]) { StartsGroup = true },
    ];

    protected override IReadOnlyList<ListPanelRow> Rows(FolioEditor editor) =>
        [.. editor.Document.Bibliography.All.Select(source => new ListPanelRow(source.Identifier, source.Identifier,
            string.Join(", ", new[] { source.Value("author"), source.Value("title") }.Where(text => !string.IsNullOrEmpty(text))))
        {
            CanGoTo = commands.FirstCitation(editor, source.Identifier) is not null,
        })];

    protected override Task ActAsync(FolioEditor editor, string action, ListPanelRow? row, CancellationToken ct)
    {
        switch (action)
        {
            case ListPanelActions.New:
                return commands.EditSourceAsync(editor, null, ct);
            case ListPanelActions.Edit when row is not null:
                return commands.EditSourceAsync(editor, row.Key, ct);
            case ListPanelActions.Insert when row is not null:
                commands.Cite(editor, row.Key);
                break;
            case ListPanelActions.Delete when row is not null:
                commands.DeleteSource(editor, row.Key);
                break;
        }
        return Task.CompletedTask;
    }

    protected override void GoTo(FolioEditor editor, ListPanelRow row)
    {
        if (commands.FirstCitation(editor, row.Key) is { } paragraph) Reveal(editor, paragraph);
    }
}
