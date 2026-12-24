using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerPartialCommands(
    IActiveSheetContext context,
    ISeriesFill series,
    ISheetFill fill,
    IStandardFilter standardFilter,
    ISheetRangeFilters rangeFilters,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts,
    ISheetDuplicator duplicator,
    DataDialogs.LedgerDialogKit kit,
    DataDialogs.ISeriesPreviewers previewers,
    ISheetValueWrites writes,
    IWorksheetTabPolicy tabs,
    ISheetRegions? regions = null,
    PulseOffice.Shell.IDocumentWorkspace? workspace = null,
    IWorkbookCheckpoints? checkpoints = null,
    ISheetBookTransfer? transfer = null,
    IProtectionKeys? protectionKeys = null,
    PulseOffice.UI.Controls.Prompts.IProtectionPasswordFields? passwordFields = null) : LedgerCommandSet(context)
{
    private PulseOffice.UI.Controls.Prompts.IProtectionPasswordFields Passwords => passwordFields ?? new PulseOffice.UI.Controls.Prompts.ProtectionPasswordFields(texts);

    private readonly IProtectionKeys _protectionKeys = protectionKeys ?? new PortableProtectionKeys();

    private readonly ISheetBookTransfer _transfer = transfer ?? new SheetBookTransfer();

    private readonly ISheetRegions _regions = regions ?? new SheetRegions();

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Command("ledger.fill.series", "sheet/fill", false, ct => SeriesAsync(ct)),
        Command("ledger.sheet.moveOrCopy", "sheet/organise", false, ct => MoveAsync(ct)),
        Command("ledger.data.standardFilter", "data/filter", false, ct => StandardFilterAsync(ct)),
        Command("ledger.file.protectStructure", "tools/protect", true, ct => ProtectAsync(ct)) with { OutsideHistory = true },
    ];

    private CommandDefinition Command(
        string id, string path, bool alwaysOn, Func<CancellationToken, Task> run) => Prototype(id) with
    {
        IconKey = id,
        MenuPath = path,
        Surface = CommandSurface.Advanced,
        RequiredState = DocumentState.DocumentOpen,
        ForbiddenState = alwaysOn ? DocumentState.None : DocumentState.ReadOnly,
        EnabledWhen = _ => Context.HasTarget,
        Execute = (_, ct) => run(ct),
    };

    private async Task SeriesAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;

        var selected = workbook.Sheets[Context.SheetIndex];
        var choice = await dialogs.ShowAsync<DataDialogs.SeriesChoice>(
            new DataDialogs.SeriesView(kit, previewers.For(selected, Context.Selection), Context.Selection.RowCount >= Context.Selection.ColumnCount),
            new DialogOptions { TitleKey = "command.ledger.fill.series.title" },
            ct).ConfigureAwait(true);

        if (choice is null) return;

        var request = new SeriesRequest(Context.Selection, choice.Kind)
        {
            ByColumns = choice.ByColumns,
            DateUnit = choice.Unit,
            Step = choice.Step,
            Stop = choice.Stop,
        };

        var sheet = workbook.Sheets[Context.SheetIndex];
        var cells = choice.Kind == SeriesKind.AutoFill ? AutoFilled(sheet, request) : Formatted(sheet, request, series.Plan(sheet, request));

        if (cells.Count == 0)
        {
            status.Report(texts["series.nothing"], NotificationSeverity.Warning);
            return;
        }

        writes.WriteCells(Context, engine, cells, texts["history.fill.series"]);
    }

    private static IReadOnlyList<(CellAddress Address, Cell Cell)> Formatted(
        Worksheet sheet, SeriesRequest request, IReadOnlyList<(CellAddress Address, CellValue Value)> plan)
    {
        var first = sheet[request.Range.Start];
        return [.. plan.Select(entry => (entry.Address, sheet[entry.Address] with
        {
            Value = entry.Value,
            Formula = null,
            StyleId = first.StyleId,
            ExplicitStyle = first.ExplicitStyle,
        }))];
    }

    private IReadOnlyList<(CellAddress Address, Cell Cell)> AutoFilled(Worksheet sheet, SeriesRequest request)
    {
        var range = WithoutUnusedEdge(sheet, request.Range);
        var source = request.ByColumns
            ? new CellRange(range.Start, new CellAddress(range.Start.Row, range.End.Column))
            : new CellRange(range.Start, new CellAddress(range.End.Row, range.Start.Column));
        if (source.Cells().All(address => sheet[address] is { HasFormula: false, Value.Kind: ValueKind.Empty })) return [];
        return fill.Extend(sheet, source, range, request.ByColumns ? FillDirection.Down : FillDirection.Right);
    }

    private async Task MoveAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        if (RefuseStructureChange(status, texts)) return;

        var home = new DataDialogs.SheetMovePlan([.. workbook.Sheets.Select(sheet => sheet.Name)], Context.SheetIndex, tabs);
        var others = OtherBooks(workbook);
        var arriving = workbook.Sheets[Context.SheetIndex].Name;
        var choice = await dialogs.ShowAsync<DataDialogs.SheetMoveChoice>(
            new DataDialogs.SheetMoveView(kit, home,
                tabs.UniqueName(workbook, arriving, keepWhenFree: false),
                [(workspace?.Active?.Title ?? string.Empty, home),
                 .. others.Select(book => (book.Document.Title, new DataDialogs.SheetMovePlan([.. book.Workbook.Sheets.Select(sheet => sheet.Name)], -1, tabs, arriving) { SuggestedCopyName = tabs.UniqueName(book.Workbook, arriving) }))]),
            new DialogOptions { TitleKey = "command.ledger.sheet.moveOrCopy.title" },
            ct).ConfigureAwait(true);

        if (choice is null) return;
        if (choice.Book > 0)
        {
            ToOtherBook(workbook, others[choice.Book - 1], choice);
            return;
        }

        var target = choice.Position;
        var copy = choice.Copy;
        var from = Context.SheetIndex;
        var source = workbook.Sheets[from];

        if (copy)
        {
            var name = choice.Name is { Length: > 0 } chosen && chosen.Trim().Length > 0 ? chosen.Trim() : tabs.UniqueName(workbook, source.Name, keepWhenFree: false);

            if (!tabs.NameAllowed(name))
            {
                status.Report(texts.Format("sheet.name.invalid", name), NotificationSeverity.Error);
                return;
            }

            if (workbook.FindSheet(name) is not null)
            {
                status.Report(texts.Format("status.sheet.nameTaken", name), NotificationSeverity.Error);
                return;
            }

            var duplicate = duplicator.Duplicate(workbook, source, name);
            var at = Math.Clamp(target, 0, workbook.Sheets.Count);

            duplicator.Insert(workbook, duplicate, at);

            Context.History?.Push(new Document.Commands.DelegateAction(
                texts["history.sheet.duplicate"],
                redo: () => duplicator.Insert(workbook, duplicate, at),
                undo: () => duplicator.Remove(workbook, duplicate)));

            Context.SelectSheet(at);
            Context.RequestRefresh();
            status.Report(texts.Format("sheet.move.copied", name));

            return;
        }

        var to = Math.Clamp(target > from ? target - 1 : target, 0, workbook.Sheets.Count - 1);
        if (to == from) return;

        workbook.MoveSheet(from, to);

        Context.History?.Push(new Document.Commands.DelegateAction(
            texts["history.sheet.move"],
            redo: () => workbook.MoveSheet(from, to),
            undo: () => workbook.MoveSheet(to, from)));

        Context.SelectSheet(to);
        Context.RequestRefresh();
    }

    private sealed record OtherBook(PulseOffice.Shell.OpenDocument Document, Workbook Workbook, Engine.Recalculation.CalculationEngine Engine);

    private List<OtherBook> OtherBooks(Workbook workbook) =>
        workspace is null || checkpoints is null ? [] :
        [.. workspace.Documents
            .Where(document => document is { Module: ModuleKind.Sheets, IsLoading: false, IsReadOnly: false })
            .Where(document => document.Model is Workbook other && !ReferenceEquals(other, workbook) && document.View is LedgerView)
            .Select(document => new OtherBook(document, (Workbook)document.Model!, ((LedgerView)document.View).Engine))];

    private void ToOtherBook(Workbook workbook, OtherBook book, DataDialogs.SheetMoveChoice choice)
    {
        var source = workbook.Sheets[Context.SheetIndex];
        var name = choice.Copy && choice.Name.Length > 0 ? choice.Name : tabs.UniqueName(book.Workbook, source.Name);
        if (book.Workbook.FindSheet(name) is not null || !tabs.NameAllowed(name))
        {
            status.Report(texts.Format("status.sheet.nameTaken", name), NotificationSeverity.Error);
            return;
        }
        if (!choice.Copy && workbook.Sheets.Count(sheet => !sheet.IsHidden) <= 1)
        {
            status.Report(texts["status.sheet.lastVisible"], NotificationSeverity.Error);
            return;
        }

        var steps = checkpoints!;
        var targetBefore = steps.Capture(book.Workbook);
        _transfer.Copy(workbook, source, book.Workbook, name, Math.Clamp(choice.Position, 0, book.Workbook.Sheets.Count), workspace?.Active?.Path);
        book.Engine.RecalculateAll();
        var targetAfter = steps.Capture(book.Workbook);
        book.Document.History.Push(new Document.Commands.DelegateAction(
            texts["history.sheet.duplicate"],
            redo: () => steps.Restore(book.Engine, book.Workbook, targetAfter),
            undo: () => steps.Restore(book.Engine, book.Workbook, targetBefore)));

        if (!choice.Copy && Context.Engine is { } engine && Context.History is { } history)
        {
            var before = steps.Capture(workbook);
            workbook.RemoveSheet(source);
            engine.RecalculateAll();
            var after = steps.Capture(workbook);
            history.Push(new Document.Commands.DelegateAction(
                texts["history.sheet.move"],
                redo: () => steps.Restore(engine, workbook, after),
                undo: () => steps.Restore(engine, workbook, before)));
            Context.SelectSheet(Math.Min(Context.SheetIndex, workbook.Sheets.Count - 1));
        }

        Context.RequestRefresh();
        workspace!.Activate(book.Document);
        if (book.Document.View is LedgerView shown && book.Workbook.FindSheet(name) is { } arrived) shown.ShowSheet(arrived);
        status.Report(texts.Format("sheet.move.toBook", name, book.Document.Title));
    }

    private async Task StandardFilterAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        if (sheet.Protection is { IsEnabled: true, AllowFilter: false })
        {
            status.Report(texts["status.protection.filter"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }
        var stored = rangeFilters.Stored(workbook, Context.SheetIndex, Context.Selection);
        var range = stored?.Range ?? (Context.Selection.IsSingleCell ? _regions.CurrentRegion(sheet, Context.Selection.Start) : Context.Selection);
        var (initial, notice) = Reloaded(stored);

        var headers = Enumerable
            .Range(range.Start.Column, range.End.Column - range.Start.Column + 1)
            .Select(column => sheet[new CellAddress(range.Start.Row, column)].Value.AsText())
            .Select((header, index) => header is { Length: > 0 }
                ? header
                : CellAddress.ColumnName(range.Start.Column + index))
            .ToList();

        var explanation = notice is null ? texts["filter.explanation"] : texts["filter.explanation"] + "\n\n" + texts[notice];
        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(explanation,
                [new Dialogs.StandardFilterField("conditions", texts["filter.conditions"], headers) { Initial = initial }], texts),
            new DialogOptions { TitleKey = "command.ledger.data.standardFilter.title", PreferredWidth = 640 },
            ct).ConfigureAwait(true);

        if (values is null) return;

        var rows = (values["conditions"] as IReadOnlyList<StandardFilterRow> ?? [])
            .Where(standardFilter.Applies)
            .ToList();

        var condition = standardFilter.Compose(rows);
        var unique = stored?.Filter is { Criteria: null, UniqueOnly: true };
        var hidden = rangeFilters.Store(Context, sheet, range, stored?.HasHeader ?? true,
            condition is null && !unique ? null : new RangeFilter { Condition = condition, UniqueOnly = unique },
            texts["command.ledger.data.standardFilter.title"]);

        status.Report(condition is null ? texts["filter.cleared"] : texts.Format("filter.hidden", hidden));
    }

    private (IReadOnlyList<StandardFilterRow> Rows, string? Notice) Reloaded(SheetRangeFilter? stored)
    {
        if (stored is null) return ([], null);
        if (stored.Filter.Criteria is not null) return ([], "filter.replacesAdvanced");
        if (stored.Filter.Condition is not { } condition) return ([], null);

        return standardFilter.Decompose(condition, Dialogs.StandardFilterEditor.MaximumConditions) is { } rows
            ? (rows, null)
            : ([], "filter.tooComplex");
    }

    private async Task ProtectAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var current = workbook.Protection;

        var values = await dialogs.ShowAsync<Dictionary<string, object>>(
            new FormPromptView(
                texts["protect.explanation"],
                [
                    new CheckField("structure", texts["protect.structure"], current.Structure || !current.IsEnabled),
                    new CheckField("windows", texts["protect.windows"], current.Windows),
                    .. Passwords.For(current.PasswordHash is not null),
                ],
                texts),
            new DialogOptions { TitleKey = "command.ledger.file.protectStructure.title" }, ct)
            .ConfigureAwait(true);

        if (values is null) return;

        if (current.PasswordHash is not null && !current.Accepts(values["password"] as string))
        {
            status.Report(texts["protect.wrongPassword"], NotificationSeverity.Error);
            return;
        }

        var password = values["password"] as string;
        var (structure, windows) = (values["structure"] is true, values["windows"] is true);
        if (!structure && !windows && !current.IsEnabled)
        {
            status.Report(texts["protect.nothing"], NotificationSeverity.Warning);
            return;
        }

        OutsideHistory(() => workbook.Protection = new WorkbookProtection
        {
            Structure = structure,
            Windows = windows,
            PasswordHash = password is { Length: > 0 } ? _protectionKeys.Create(password) : null,
        });

        status.Report(texts[(structure, windows) switch
        {
            (true, true) => "protect.on.both",
            (true, false) => "protect.on",
            (false, true) => "protect.on.windows",
            _ => "protect.off",
        }]);
    }
}
