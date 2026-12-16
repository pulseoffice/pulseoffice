using PulseOffice.Documents.UI.Commands;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Panels;

namespace PulseOffice.Documents.UI.Panels;

public sealed class FolioSectionSource(IActiveFolioContext context, FolioSectionCommands sections, ITextCatalog texts) : FolioListSource(context)
{
    public override string Name => texts["panel.sections.title"];

    public override string EmptyText => texts["folio.section.none"];

    public override string? DefaultAction => ListPanelActions.Edit;

    public override IReadOnlyList<ListPanelAction> Actions =>
    [
        new ListPanelAction(ListPanelActions.Edit, "panel.style.edit", texts["listPanel.edit"]),
        new ListPanelAction(ListPanelActions.Delete, "ui.delete", texts["folio.section.remove"]),
    ];

    protected override IReadOnlyList<ListPanelRow> Rows(FolioEditor editor) =>
        [.. sections.All(editor).Select(section => new ListPanelRow(section.Id, section.Name, Detail(section)))];

    protected override Task ActAsync(FolioEditor editor, string action, ListPanelRow? row, CancellationToken ct) =>
        row is null ? Task.CompletedTask
        : action == ListPanelActions.Delete ? sections.RemoveAsync(editor, row.Key, ct)
        : sections.EditAsync(editor, row.Key, ct);

    protected override void GoTo(FolioEditor editor, ListPanelRow row)
    {
        if (sections.All(editor).FirstOrDefault(section => section.Id == row.Key) is { } section)
            Reveal(editor, sections.LeadParagraph(section, editor.Caret.ParagraphId));
    }

    private string Detail(Blocks.SectionBlock section) =>
        string.Join(", ", new[]
        {
            texts.Format("folio.section.columnsCount", section.Columns.Count),
            section.Protected ? texts["folio.section.protected"] : null,
            section.Hidden ? texts["folio.section.hidden"] : null,
        }.Where(text => text is not null));
}
