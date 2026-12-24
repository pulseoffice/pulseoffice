using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Localization;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.Panels;

public sealed class LedgerAccessibilitySource(
    IActiveSheetContext context, IAlternativeTextCheck alternative, IDialogService dialogs, ITextCatalog texts,
    PulseOffice.UI.Controls.Objects.IObjectNames? objects = null) : LedgerListSource(context)
{
    private readonly PulseOffice.UI.Controls.Objects.IObjectNames _objects = objects ?? new PulseOffice.UI.Controls.Objects.ObjectNames(texts);

    private const string TitleKey = "title";

    public override string Name => texts["panel.accessibility.title"];

    public override string EmptyText => texts["folio.accessibility.clean"];

    public override string? Hint => texts["accessibility.panelHint"];

    public override string? DefaultAction => ListPanelActions.Fix;

    public override IReadOnlyList<ListPanelAction> Actions =>
        [new ListPanelAction(ListPanelActions.Fix, "panel.style.edit", texts["listPanel.fix"])];

    protected override IReadOnlyList<ListPanelRow> Rows(Workbook workbook)
    {
        var rows = new List<ListPanelRow>();
        if (string.IsNullOrWhiteSpace(workbook.Properties.Title))
            rows.Add(new ListPanelRow(TitleKey, texts["folio.accessibility.missingTitle"]) { CanGoTo = false });
        for (var index = 0; index < workbook.Sheets.Count; index++)
        {
            var sheet = workbook.Sheets[index];
            rows.AddRange(sheet.Objects.Where(placed => alternative.Missing(placed.Content))
                .Select(placed => new ListPanelRow(Key(index, placed.Id), texts["folio.accessibility.missingAltText"], sheet.Name + " · " + _objects.Readable(placed.Content, sheet.Objects.Select(other => other.Content)))));
        }
        return rows;
    }

    protected override async Task ActAsync(Workbook workbook, string action, ListPanelRow? row, CancellationToken ct)
    {
        if (row is null) return;
        if (row.Key == TitleKey)
        {
            if (await AskAsync(texts["folio.accessibility.fix.title"], ct).ConfigureAwait(true) is not { } title) return;
            var before = workbook.Properties.Title;
            workbook.Properties.Title = title;
            Context.History?.Push(new DelegateAction(texts["listPanel.fix"], redo: () => workbook.Properties.Title = title, undo: () => workbook.Properties.Title = before));
            return;
        }
        if (Find(workbook, row) is not { } found) return;
        if (await AskAsync(texts["folio.accessibility.fix.altText"], ct).ConfigureAwait(true) is not { } description) return;
        var objects = workbook.Sheets[found.Sheet].Objects;
        var index = objects.FindIndex(placed => placed.Id == found.Placed.Id);
        if (index < 0) return;
        var previous = objects[index];
        var updated = previous with { Content = previous.Content with { Description = description } };
        objects[index] = updated;
        Context.History?.Push(new DelegateAction(texts["command.ledger.image.altText.title"],
            redo: () => objects[index] = updated,
            undo: () => objects[index] = previous));
        Context.RequestRefresh();
    }

    protected override void GoTo(Workbook workbook, ListPanelRow row)
    {
        if (Find(workbook, row) is not { } found) return;
        if (Context.SheetIndex != found.Sheet) Context.SelectSheet(found.Sheet);
        Context.RevealCell(found.Placed.Anchor);
        Context.SelectObject(found.Placed);
    }

    private async Task<string?> AskAsync(string label, CancellationToken ct)
    {
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(texts["folio.accessibility.fix.explanation"], [new TextField("value", label, string.Empty)], texts),
            new DialogOptions { TitleKey = "panel.accessibility.title" }, ct).ConfigureAwait(true);
        return values?["value"] is string text && text.Trim() is { Length: > 0 } trimmed ? trimmed : null;
    }

    private static string Key(int sheet, string id) => sheet.ToString(System.Globalization.CultureInfo.InvariantCulture) + ":" + id;

    private static (int Sheet, PlacedObject Placed)? Find(Workbook workbook, ListPanelRow row)
    {
        for (var index = 0; index < workbook.Sheets.Count; index++)
            if (workbook.Sheets[index].Objects.FirstOrDefault(placed => Key(index, placed.Id) == row.Key) is { } placed) return (index, placed);
        return null;
    }
}
