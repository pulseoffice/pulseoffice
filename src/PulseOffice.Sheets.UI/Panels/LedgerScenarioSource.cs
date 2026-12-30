using PulseOffice.Document.Commands;
using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Panels;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI.Panels;

public sealed class LedgerScenarioSource(
    IActiveSheetContext context,
    IScenarioManager scenarios,
    Dialogs.IScenarioPlanner planner,
    IDialogService dialogs,
    IStatusBarService status,
    Dialogs.ISheetReferenceSources sources,
    Dialogs.ISheetReferenceReader reader,
    ISheetEditGuard guard,
    PulseOffice.Sheets.Engine.Operations.ICellSearchText cellText,
    PulseOffice.Sheets.Formatting.ISpreadsheetLocale locale,
    ITextCatalog texts,
    ILocalFormulas formulas) : LedgerListSource(context)
{
    public const string Duplicate = "duplicate";
    public const string Up = "up";
    public const string Down = "down";

    public override string Name => texts["panel.scenarios.title"];

    public override string EmptyText => texts["scenarios.none"];

    public override string? Hint => texts["scenarios.explanation"];

    public override string? DefaultAction => ListPanelActions.Apply;

    public override IReadOnlyList<ListPanelAction> Actions =>
    [
        new ListPanelAction(ListPanelActions.Apply, "ui.check", texts["scenarios.show"]),
        new ListPanelAction(ListPanelActions.New, "panel.style.new", texts["scenarios.add"]) { NeedsRow = false, StartsGroup = true },
        new ListPanelAction(ListPanelActions.Edit, "panel.style.edit", texts["listPanel.edit"]),
        new ListPanelAction(Duplicate, "ui.duplicate", texts["scenarios.duplicate"]),
        new ListPanelAction(ListPanelActions.Delete, "ui.delete", texts["scenarios.delete"]),
        new ListPanelAction(Up, "ui.chevronUp", texts["scenarios.up"]) { StartsGroup = true },
        new ListPanelAction(Down, "ui.chevronDown", texts["scenarios.down"]),
    ];

    protected override IReadOnlyList<ListPanelRow> Rows(Workbook workbook) =>
        [.. Sheet(workbook).Scenarios.Select((scenario, index) => new ListPanelRow(Key(Sheet(workbook).Scenarios, index), scenario.Name,
            string.IsNullOrWhiteSpace(scenario.Comment) ? scenario.AreasText : scenario.AreasText + " · " + scenario.Comment))];

    protected override bool CanAct(Workbook workbook, string action, ListPanelRow? row)
    {
        var count = Sheet(workbook).Scenarios.Count;
        var index = Index(workbook, row);
        return action switch
        {
            ListPanelActions.New => Context.Engine is not null,
            Up => index > 0,
            Down => index >= 0 && index < count - 1,
            ListPanelActions.Apply => index >= 0 && Context.Engine is not null,
            _ => index >= 0 && index < count,
        };
    }

    protected override async Task ActAsync(Workbook workbook, string action, ListPanelRow? row, CancellationToken ct)
    {
        var sheet = Sheet(workbook);
        var list = sheet.Scenarios.ToList();
        var index = Index(workbook, row);
        switch (action)
        {
            case ListPanelActions.Apply when index >= 0 && index < list.Count:
                Show(workbook, list[index]);
                return;
            case ListPanelActions.New when Context.Engine is { } engine:
                var next = planner.NextName(list.Select(item => item.Name), texts["scenarios.stem"]);
                if (await AskAsync(next, string.Empty, Context.Selection, editableRange: true, ct).ConfigureAwait(true) is not { Row: var created }) return;
                list.Add(scenarios.Capture(engine, Context.SheetIndex, created.Range, created.Name, created.Comment));
                break;
            case ListPanelActions.Edit when index >= 0:
                var current = list[index];
                if (await AskAsync(current.Name, current.Comment ?? string.Empty, current.Range, editableRange: false, ct, current).ConfigureAwait(true) is not { } edited) return;
                list[index] = edited.Values is { } values ? values with { Name = edited.Row.Name, Comment = edited.Row.Comment } : current with { Name = edited.Row.Name, Comment = edited.Row.Comment };
                break;
            case Duplicate when index >= 0:
                list.Insert(index + 1, list[index] with { Name = planner.NextName(list.Select(item => item.Name), list[index].Name + " ") });
                break;
            case ListPanelActions.Delete when index >= 0:
                list.RemoveAt(index);
                break;
            case Up when index > 0:
                (list[index - 1], list[index]) = (list[index], list[index - 1]);
                break;
            case Down when index >= 0 && index < list.Count - 1:
                (list[index + 1], list[index]) = (list[index], list[index + 1]);
                break;
            default:
                return;
        }
        Store(sheet, list);
    }

    protected override void GoTo(Workbook workbook, ListPanelRow row)
    {
        var list = Sheet(workbook).Scenarios;
        if (Index(workbook, row) is var index and >= 0 && index < list.Count) Reveal(Context.SheetIndex, list[index].Range);
    }

    private void Store(Worksheet sheet, List<Scenario> after)
    {
        List<Scenario> before = [.. sheet.Scenarios];
        void Set(List<Scenario> list)
        {
            sheet.Scenarios.Clear();
            sheet.Scenarios.AddRange(list);
        }
        Set(after);
        Context.History?.Push(new DelegateAction(texts["command.ledger.analysis.scenarios.title"], redo: () => Set(after), undo: () => Set(before)));
    }

    private void Show(Workbook workbook, Scenario chosen)
    {
        if (Context.Engine is not { } engine) return;
        var sheetIndex = Context.SheetIndex;
        if (!chosen.Areas.All(area => guard.CanWrite(workbook, Sheet(workbook), area)))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }
        var previous = scenarios.Apply(engine, sheetIndex, chosen);
        Context.History?.Push(new DelegateAction(
            texts["command.ledger.analysis.scenarios.title"],
            redo: () =>
            {
                scenarios.Apply(engine, sheetIndex, chosen);
                Context.RequestRefresh();
            },
            undo: () =>
            {
                scenarios.Restore(engine, sheetIndex, previous);
                Context.RequestRefresh();
            }));
        Context.RequestRefresh();
        status.Report(texts.Format("status.analysis.scenarioApplied", chosen.Name));
    }

    private async Task<(Dialogs.ScenarioRow Row, Scenario? Values)?> AskAsync(string name, string comment, Addressing.CellRange range, bool editableRange, CancellationToken ct, Scenario? existing = null)
    {
        List<FormField> fields =
        [
            new TextField("name", texts["scenarios.name"], name),
            new TextField("comment", texts["scenarios.comment"], comment),
        ];
        if (editableRange) fields.Add(new RangeField("range", texts["scenarios.range"], range.ToString(), sources.For(Dialogs.ReferenceShape.Range)));
        var cells = existing is null || Context.Workbook is null ? [] : existing.Addresses.Order().Take(MaximumValueFields).ToList();
        var initial = cells.ToDictionary(address => address, address => Shown(existing!.CellAt(address)));
        foreach (var address in cells)
            fields.Add(new TextField(ValueKey(address), ValueLabel(Sheet(Context.Workbook!), address), initial[address]));
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(new FormPromptView(texts["scenarios.form.explanation"], fields, texts),
            new DialogOptions { TitleKey = "dialog.scenarios.title" }, ct).ConfigureAwait(true);
        if (values is null) return null;
        var row = new Dialogs.ScenarioRow(null, (values["name"] as string ?? string.Empty).Trim(), (values["comment"] as string ?? string.Empty).Trim(),
            editableRange && Context.Workbook is { } workbook && reader.ReadLocal(workbook, values["range"] as string ?? string.Empty, Context.SheetIndex, Dialogs.ReferenceShape.Range) is { } read ? read : range);
        if (planner.InvalidRows([row]).Count > 0)
        {
            status.Report(texts.Format("status.scenarios.badName", 1), NotificationSeverity.Error);
            return null;
        }
        var changed = cells.Where(address => values.TryGetValue(ValueKey(address), out var typed) && (typed as string ?? string.Empty) != initial[address]).ToList();
        return (row, changed.Count == 0 ? null : Edited(existing!, changed.ToDictionary(address => address, address => values[ValueKey(address)] as string ?? string.Empty)));
    }

    private const int MaximumValueFields = 32;

    private static string ValueKey(Addressing.CellAddress address) => "value:" + address.ToA1();

    private string ValueLabel(Worksheet sheet, Addressing.CellAddress address)
    {
        for (var column = address.Column - 1; column >= 0; column--)
        {
            var value = sheet.GetValue(new Addressing.CellAddress(address.Row, column));
            if (value.Kind == Values.ValueKind.Text && value.ToString().Trim() is { Length: > 0 } label) return address.ToA1() + " · " + label;
            if (value.Kind != Values.ValueKind.Empty) break;
        }
        return address.ToA1();
    }

    private string Shown(ScenarioCell cell) =>
        cell.HasFormula ? formulas.Shown("=" + cell.Formula) : cell.Value.Kind == Values.ValueKind.Empty ? string.Empty
            : cell.Value.Kind == Values.ValueKind.Number ? cell.Value.AsNumber().ToString(locale.Culture) : cell.Value.ToString();

    private Scenario Edited(Scenario scenario, IReadOnlyDictionary<Addressing.CellAddress, string> typed)
    {
        var values = new Dictionary<Addressing.CellAddress, Values.CellValue>(scenario.Values);
        var expressions = new Dictionary<Addressing.CellAddress, string>(scenario.Formulas);
        foreach (var (address, text) in typed)
        {
            expressions.Remove(address);
            if (text.StartsWith('=') && text.Length > 1)
            {
                expressions[address] = formulas.Canonical(text)[1..];
                values[address] = Values.CellValue.Empty;
            }
            else values[address] = text.Length == 0 ? Values.CellValue.Empty : cellText.Parse(text);
        }
        return scenario with { Values = values, Formulas = expressions };
    }

    private Worksheet Sheet(Workbook workbook) => workbook.Sheets[Context.SheetIndex];

    private int Index(Workbook workbook, ListPanelRow? row)
    {
        if (row is null) return -1;
        var list = Sheet(workbook).Scenarios;
        for (var index = 0; index < list.Count; index++)
            if (Key(list, index) == row.Key) return index;
        return -1;
    }

    private static string Key(IReadOnlyList<Scenario> scenarios, int index)
    {
        var name = scenarios[index].Name;
        var occurrence = 0;
        for (var before = 0; before < index; before++)
            if (string.Equals(scenarios[before].Name, name, StringComparison.Ordinal)) occurrence++;
        return occurrence == 0 ? name : name + "\u001F" + occurrence.ToString(System.Globalization.CultureInfo.InvariantCulture);
    }
}
