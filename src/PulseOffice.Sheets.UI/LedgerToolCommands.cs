using PulseOffice.UI.Controls.Notifications;
using System.Globalization;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerToolCommands(
    IActiveSheetContext context,
    ISheetSnapshots snapshots,
    ISheetSubtotals subtotals,
    ITextToColumns textToColumns,
    IDialogService dialogs,
    IStatusBarService status,
    ISheetEditGuard guard,
    ISheetSortGate sortGate,
    Dialogs.IValidationRules validationRules,
    IValidationPlacement validationPlacement,
    Dialogs.ISheetReferenceSources references,
    Dialogs.ISheetReferenceReader reader,
    ITextCatalog texts,
    DataDialogs.LedgerSortServices sorting,
    DataDialogs.LedgerDialogKit kit,
    DataDialogs.ILedgerDialogProbes probes,
    ISheetRangeFilters rangeFilters,
    ICellOverwritePrompt overwrite,
    PulseOffice.UI.Controls.Panels.ILivePreviewModals liveModals,
    IValidationAlertContents alertContents,
    ILocalFormulas formulas,
    PulseOffice.Sheets.Styling.ITableLookLayer? tableLooks = null) : LedgerCommandSet(context)
{
    private readonly PulseOffice.Sheets.Styling.ITableLookLayer _tableLooks = tableLooks ?? new PulseOffice.Sheets.Styling.TableLookLayer(new PulseOffice.Document.Tables.TableStylePresets());

    private static readonly SubtotalFunction[] Functions =
    [
        SubtotalFunction.Sum, SubtotalFunction.Count, SubtotalFunction.Average,
        SubtotalFunction.Max, SubtotalFunction.Min, SubtotalFunction.Product, SubtotalFunction.CountNumbers,
        SubtotalFunction.StandardDeviation, SubtotalFunction.StandardDeviationPopulation,
        SubtotalFunction.Variance, SubtotalFunction.VariancePopulation,
    ];

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Tool("ledger.data.sort", "data", ct => SortAsync(ct)),
        Tool("ledger.data.subtotals", "data/tools", ct => SubtotalsAsync(ct)),
        Tool("ledger.data.textToColumns", "data/tools", ct => TextToColumnsAsync(ct)),
        Tool("ledger.data.validation", "data/tools", ct => ValidationAsync(ct)),
        Tool("ledger.data.statistics", "data/analysis", ct => StatisticsAsync(ct)),
    ];

    private CommandDefinition Tool(string id, string path, Func<CancellationToken, Task> run) =>
        Prototype(id) with
        {
            MenuPath = path,
            ContextPaths = id.EndsWith("validation", StringComparison.Ordinal) ? ["cell/data"] : [],
            Surface = id.EndsWith("validation", StringComparison.Ordinal)
                ? CommandSurface.Advanced | CommandSurface.ContextMenu
                : CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = id.EndsWith("statistics", StringComparison.Ordinal) ? DocumentState.None : DocumentState.ReadOnly,
            RequiredSelection = SelectionKind.Cell | SelectionKind.CellRange,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => run(ct),
        };

    private async Task SortAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        var range = Context.Selection.IsSingleCell ? sorting.Regions.CurrentRegion(sheet, Context.Selection.Start) : Context.Selection;
        if (BoundedToUsed(sheet, range) is not { RowCount: >= 2 } bounded)
        {
            status.Report(texts["status.tools.nothing"], NotificationSeverity.Warning);
            return;
        }

        if (sortGate.RefusesBeforeChoice(workbook, sheet, bounded)) return;

        var remembered = sorting.Memory.Recall(workbook, Context.SheetIndex, bounded);
        var orders = sorting.Orders.Including(remembered?.Fields.Select(field => field.CustomOrder).OfType<IReadOnlyList<string>>() ?? []);
        var headers = Headers(sheet, bounded);
        var letters = Enumerable.Range(bounded.Start.Column, bounded.ColumnCount)
            .Select(column => texts.Format("sort.levels.columnLetter", CellAddress.ColumnName(column)))
            .ToList();
        var rowLetters = Enumerable.Range(bounded.Start.Row, bounded.RowCount)
            .Select(row => texts.Format("sort.levels.rowNumber", row + 1))
            .ToList();
        var leftToRight = remembered?.LeftToRight == true;
        var active = Context.ActiveCell;
        var start = leftToRight
            ? Math.Clamp(active.Row - bounded.Start.Row, 0, bounded.RowCount - 1)
            : Math.Clamp(active.Column - bounded.Start.Column, 0, bounded.ColumnCount - 1);

        var choice = await sorting.Dialog.AskAsync(new PulseOffice.UI.Controls.Sorting.SortLevelsRequest(
            "command.ledger.data.sort.title", headers, letters)
        {
            HasHeader = sorting.Headers.LooksLikeHeader(sheet, bounded),
            CustomOrders = [.. orders.Select(order => order.Label)],
            CaseSensitive = remembered?.CaseSensitive == true,
            Natural = remembered?.Natural == true,
            OffersNatural = true,
            RowHeaders = RowHeaders(sheet, bounded),
            RowLetters = rowLetters,
            LeftToRight = leftToRight,
            Initial = InitialLevels(remembered, orders, start, fromActiveCell: true, sheet, bounded),
            ExplanationKey = "tools.sort.explanation",
            SortOnChoices = [.. SortBases.Select(basis => texts["sort.on." + char.ToLowerInvariant(basis.ToString()[0]) + basis.ToString()[1..]])],
            Marks = query => [.. MarksOf(sheet, bounded, query.Column, query.SortOn, query.LeftToRight, query.HasHeader).Select(MarkChoice)],
            AddOrder = text =>
            {
                if (sorting.Lists.Add(text) is not [var first, ..] added) return null;
                orders = [.. orders, .. added.Where(order => !orders.Any(known => known.Items.SequenceEqual(order.Items, StringComparer.CurrentCultureIgnoreCase)))];
                return new PulseOffice.UI.Controls.Sorting.SortOrderAddition(
                    [.. orders.Select(order => order.Label)],
                    orders.ToList().FindIndex(order => order.Items.SequenceEqual(first.Items, StringComparer.CurrentCultureIgnoreCase)));
            },
        }, ct).ConfigureAwait(true);

        if (choice is null) return;
        if (!ReferenceEquals(Context.Workbook, workbook) || !ReferenceEquals(workbook.Sheets.ElementAtOrDefault(Context.SheetIndex), sheet)) return;
        var chosenOrientation = choice.LeftToRight ? SortOrientation.LeftToRight : SortOrientation.TopToBottom;
        if (sortGate.Refuses(workbook, sheet, bounded, choice.HasHeader, chosenOrientation)) return;

        var keys = choice.Levels
            .Select(level => new Engine.Operations.SortKey(level.Column, !level.Descending)
            {
                CaseSensitive = choice.CaseSensitive,
                Natural = choice.Natural,
                CustomOrder = level.CustomOrder >= 0 && level.CustomOrder < orders.Count ? orders[level.CustomOrder].Items : null,
                Mark = level.SortOn > 0 && MarksOf(sheet, bounded, level.Column, level.SortOn, choice.LeftToRight, choice.HasHeader) is { Count: > 0 } marks
                    ? marks[Math.Clamp(level.Mark, 0, marks.Count - 1)] : null,
            })
            .ToList();

        using (Context.History?.BeginTransaction(texts["history.ledger.sort"]))
        {
            sorting.Sorter.Sort(sheet, bounded, keys, choice.HasHeader, Context.History, texts["history.ledger.sort"], chosenOrientation);
            _tableLooks.Refresh(workbook, Context.SheetIndex, [bounded], Context.History, texts["history.ledger.sort"]);
            sorting.Memory.Remember(workbook, Context.SheetIndex, bounded, keys, Context.History, texts["history.ledger.sort"], choice.HasHeader, chosenOrientation);
        }
        if (sheet.AutoFilter.Range is { } filtered && filtered.Contains(bounded.Start)) rangeFilters.Refresh(Context, sheet);
        Context.RequestRefresh();
        var lines = choice.LeftToRight ? bounded.ColumnCount : bounded.RowCount;
        var sortedRows = lines - (choice.HasHeader ? 1 : 0);
        status.Report(keys.Count == 1
            ? texts.Format("status.tools.sortedOneLevel", sortedRows)
            : texts.Format("status.tools.sorted", sortedRows, keys.Count), NotificationSeverity.Success);
    }

    private static readonly SortBasis[] SortBases = Enum.GetValues<SortBasis>();

    private IReadOnlyList<SortMark> MarksOf(Worksheet sheet, CellRange range, int line, int sortOn, bool? leftToRight = null, bool? hasHeader = null)
    {
        if (sortOn <= 0 || sortOn >= SortBases.Length) return [];
        var across = leftToRight ?? sorting.Memory.Recall(sheet.Owner!, sheet.Owner!.IndexOf(sheet), range)?.LeftToRight == true;
        var header = hasHeader ?? sorting.Headers.LooksLikeHeader(sheet, range);
        var cells = across
            ? new CellRange(new CellAddress(range.Start.Row + line, range.Start.Column + (header ? 1 : 0)), new CellAddress(range.Start.Row + line, range.End.Column))
            : new CellRange(new CellAddress(range.Start.Row + (header ? 1 : 0), range.Start.Column + line), new CellAddress(range.End.Row, range.Start.Column + line));
        return sorting.Appearance.MarksIn(sheet, cells, SortBases[sortOn]);
    }

    private PulseOffice.UI.Controls.Sorting.SortMarkChoice MarkChoice(SortMark mark) => mark.Basis switch
    {
        SortBasis.Icon when mark.Icon is { } icon => new(texts.Format("sort.mark.icon", icon.Set, icon.Index + 1)),
        SortBasis.CellColor when mark.ColorHex is null => new(texts["sort.mark.noFill"]),
        _ => new(mark.ColorHex ?? string.Empty, mark.ColorHex),
    };

    private IReadOnlyList<PulseOffice.UI.Controls.Sorting.SortLevel> InitialLevels(
        SortSettings? remembered, IReadOnlyList<DataDialogs.CustomSortOrder> orders, int start, bool fromActiveCell, Worksheet sheet, CellRange range)
    {
        var stored = remembered?.Fields
            .Select(field => new PulseOffice.UI.Controls.Sorting.SortLevel(field.ColumnOffset, !field.Ascending, CustomOrderIndex(orders, field.CustomOrder))
            {
                SortOn = field.Mark is { } mark ? Array.IndexOf(SortBases, mark.Basis) : 0,
                Mark = field.Mark is { } chosen ? Math.Max(0, MarksOf(sheet, range, field.ColumnOffset, Array.IndexOf(SortBases, chosen.Basis), remembered.LeftToRight).ToList().IndexOf(chosen)) : 0,
            })
            .ToList() ?? [];
        if (stored.Count == 0) return [new PulseOffice.UI.Controls.Sorting.SortLevel(start)];
        if (!fromActiveCell || stored[0].Column == start) return stored;
        return [stored.FirstOrDefault(level => level.Column == start) ?? new PulseOffice.UI.Controls.Sorting.SortLevel(start), .. stored.Where(level => level.Column != start)];
    }

    private IReadOnlyList<string> RowHeaders(Worksheet sheet, CellRange range) =>
        [.. Enumerable.Range(range.Start.Row, range.RowCount).Select(row =>
            sheet.GetValue(new CellAddress(row, range.Start.Column)) is { IsEmpty: false } value
                ? value.ToString()
                : texts.Format("sort.levels.rowNumber", row + 1))];

    private int CustomOrderIndex(IReadOnlyList<DataDialogs.CustomSortOrder> orders, IReadOnlyList<string>? items)
    {
        if (items is not { Count: > 0 }) return -1;
        for (var index = 0; index < orders.Count; index++)
            if (orders[index].Items.SequenceEqual(items, StringComparer.OrdinalIgnoreCase)) return index;
        return -1;
    }

    private async Task SubtotalsAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook || Context.Engine is not { } engine) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        if (Protected(sheet)) return;
        var selected = Context.Selection.IsSingleCell ? sorting.Regions.CurrentRegion(sheet, Context.Selection.Start) : Context.Selection;
        if (BoundedToUsed(sheet, selected) is not { } range)
        {
            status.Report(texts["status.tools.nothing"], NotificationSeverity.Warning);
            return;
        }

        var headers = Headers(sheet, range);

        var functionNames = Functions.Select(function => texts[$"subtotal.{Camel(function.ToString())}"]).ToList();
        var answers = await AskLiveAsync("subtotals",
        [
            new ChoiceField("group", texts["tools.groupColumn"], headers),
            new ChoiceField("then1", texts["tools.subtotals.thenBy"], [texts["tools.subtotals.none"], .. headers]),
            new ChoiceField("then2", texts["tools.subtotals.thenBy"], [texts["tools.subtotals.none"], .. headers]),
            new Dialogs.SubtotalColumnsField("values", texts["tools.valueColumns"], headers, functionNames,
                [new Dialogs.SubtotalColumnChoice(headers.Count - 1, 0)]),
            new CheckField("header", texts["tools.hasHeader"], true),
            new CheckField("replace", texts["tools.subtotals.replace"], true),
            new CheckField("outline", texts["tools.subtotals.outline"], true),
            new CheckField("breaks", texts["tools.subtotals.pageBreaks"]),
            new CheckField("below", texts["tools.subtotals.summaryBelow"], true),
        ],
            preview =>
            {
                if (SubtotalFrom(preview, range) is { } shown && subtotals.Plan(sheet, shown).Rows.Count > 0
                    && !subtotals.SplitsArrays(workbook, Context.SheetIndex, shown))
                    ApplySubtotals(engine, sheet, shown);
            }, ct).ConfigureAwait(true);

        if (answers is null) return;

        if (SubtotalFrom(answers, range) is not { } request)
        {
            status.Report(texts["tools.subtotals.noColumns"], NotificationSeverity.Warning);
            return;
        }

        if (subtotals.Plan(sheet, request).Rows.Count == 0)
        {
            status.Report(texts["status.tools.nothing"], NotificationSeverity.Warning);
            return;
        }

        if (subtotals.SplitsArrays(workbook, Context.SheetIndex, request))
        {
            status.Report(texts["status.structure.arrays"], NotificationSeverity.Error);
            return;
        }

        var inserted = ApplySubtotals(engine, sheet, request);
        status.Report(texts.Format("status.tools.subtotals", inserted), NotificationSeverity.Success);
    }

    private int ApplySubtotals(Engine.Recalculation.CalculationEngine engine, Worksheet sheet, SubtotalRequest request)
    {
        var before = snapshots.Capture(sheet);
        var inserted = subtotals.Apply(engine, Context.SheetIndex, request).Inserted;
        Record(engine, sheet, before, texts["command.ledger.data.subtotals.title"]);
        return inserted;
    }

    private SubtotalRequest? SubtotalFrom(IReadOnlyDictionary<string, object> answers, CellRange range)
    {
        var values = answers["values"] as IReadOnlyList<Dialogs.SubtotalColumnChoice> ?? [];
        if (values.Count == 0) return null;

        var functions = values.ToDictionary(value => range.Start.Column + value.Offset, value => Functions[value.Function]);
        var distinct = functions.Values.Distinct().ToList();
        return new SubtotalRequest(
            range,
            GroupColumn: range.Start.Column + (int)answers["group"],
            ValueColumns: [.. functions.Keys])
        {
            ThenGroupColumns = [.. new[] { (int)answers["then1"], (int)answers["then2"] }
                .Where(choice => choice > 0)
                .Select(choice => range.Start.Column + choice - 1)],
            Function = distinct[0],
            ColumnFunctions = functions,
            HasHeader = (bool)answers["header"],
            ReplaceCurrent = (bool)answers["replace"],
            Outline = (bool)answers["outline"],
            PageBreaks = (bool)answers["breaks"],
            SummaryBelow = (bool)answers["below"],
            FunctionLabel = distinct.Count == 1 ? texts[$"subtotal.{Camel(distinct[0].ToString())}"] : texts["tools.subtotals.result"],
            GrandTotalLabel = texts["pivot.grandTotal"],
        };
    }

    private async Task TextToColumnsAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook || Context.Engine is not { } engine) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        if (!guard.CanWrite(workbook, sheet, Context.Selection))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        var range = Context.Selection;
        var sample = Enumerable.Range(range.Start.Row, Math.Min(range.RowCount, 8))
            .Select(row => sheet.GetValue(new CellAddress(row, range.Start.Column)))
            .Where(value => value.Kind == ValueKind.Text)
            .Select(value => value.AsText())
            .ToList();

        var answers = await AskLiveAsync("textToColumns",
            [new Dialogs.TextToColumnsField("options", sample, range, textToColumns) { Initial = Dialogs.TextToColumnsChoice.ForSample(sample) }],
            preview =>
            {
                if (preview.GetValueOrDefault("options") is not Dialogs.TextToColumnsChoice shown || !shown.IsUsable) return;
                var planned = textToColumns.Plan(sheet, shown.Request(range));
                if (planned.Values.Count == 0 || !guard.CanWrite(workbook, sheet, Written(planned))) return;
                WriteColumns(engine, sheet, planned);
            }, ct).ConfigureAwait(true);

        if (answers?.GetValueOrDefault("options") is not Dialogs.TextToColumnsChoice choice) return;

        if (!choice.IsUsable)
        {
            status.Report(texts["textToColumns.noSeparator"], NotificationSeverity.Warning);
            return;
        }

        var plan = textToColumns.Plan(sheet, choice.Request(range));

        if (plan.Values.Count == 0)
        {
            status.Report(texts["status.tools.nothing"], NotificationSeverity.Warning);
            return;
        }

        if (!guard.CanWrite(workbook, sheet, Written(plan)))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        var occupied = plan.Values.Keys.Count(address => address.Column > range.End.Column && !sheet.GetValue(address).IsEmpty);
        if (occupied > 0)
        {
            if (!await overwrite.ConfirmAsync(occupied, ct).ConfigureAwait(true)) return;
            if (!ReferenceEquals(Context.Workbook, workbook) || !ReferenceEquals(Context.Engine, engine)
                || !ReferenceEquals(workbook.Sheets.ElementAtOrDefault(Context.SheetIndex), sheet)) return;
        }

        WriteColumns(engine, sheet, plan);
        status.Report(texts.Format("status.tools.textToColumns", plan.WidestRow));
    }

    private void WriteColumns(Engine.Recalculation.CalculationEngine engine, Worksheet sheet, TextToColumnsPlan plan)
    {
        var before = snapshots.Capture(sheet);
        var sheetIndex = Context.SheetIndex;
        engine.Batch(() =>
        {
            foreach (var (address, value) in plan.Values)
                engine.SetValue(new SheetCell(sheetIndex, address), value);
        });
        if (sheet.Owner is { } workbook)
            foreach (var address in plan.Dates)
                sheet.SetStyle(address, workbook.Styles.Derive(sheet.StyleIdAt(address), style => style with { NumberFormatId = ShortDateFormatId }));
        Record(engine, sheet, before, texts["command.ledger.data.textToColumns.title"]);
    }

    private const int ShortDateFormatId = 14;

    private static CellRange Written(TextToColumnsPlan plan) => new(
        new CellAddress(plan.Values.Min(entry => entry.Key.Row), plan.Values.Min(entry => entry.Key.Column)),
        new CellAddress(plan.Values.Max(entry => entry.Key.Row), plan.Values.Max(entry => entry.Key.Column)));

    private Dialogs.ValidationDraft Shown(Dialogs.ValidationDraft draft) => draft with
    {
        First = draft.Kind == ValidationKind.Custom || !IsLiteral(draft.First) ? formulas.Shown(draft.First) : draft.First,
        Second = IsLiteral(draft.Second) ? draft.Second : formulas.Shown(draft.Second),
        ListRange = formulas.Shown(draft.ListRange),
    };

    private Dialogs.ValidationDraft Canonical(Dialogs.ValidationDraft draft) => draft with
    {
        First = draft.Kind == ValidationKind.Custom || !IsLiteral(draft.First) ? formulas.Canonical(draft.First) : draft.First,
        Second = IsLiteral(draft.Second) ? draft.Second : formulas.Canonical(draft.Second),
        ListRange = formulas.Canonical(draft.ListRange),
    };

    private static bool IsLiteral(string text) =>
        text.Trim().Length == 0 || double.TryParse(text, System.Globalization.NumberStyles.Any, System.Globalization.CultureInfo.InvariantCulture, out _);

    private readonly ValidationAnchoring _anchoring = new();

    private async Task ValidationAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var sheet = workbook.Sheets[Context.SheetIndex];
        if (Protected(sheet)) return;

        var range = Context.Selection;
        var areas = DistinctAreas;
        var existing = sheet.Validations.LastOrDefault(rule => rule.Range.Contains(range.Start));
        var initial = Shown(validationRules.From(existing));

        var criteria = new Dialogs.ValidationCriteriaEditor(
            new Dialogs.ValidationCriteriaField("criteria", initial, validationRules,
                new Dialogs.FormulaReferenceSource(references.For(Dialogs.ReferenceShape.Range), formulas), kit.Icons), texts);
        var help = new DataDialogs.ValidationHelpPane(kit, initial.InputTitle, initial.InputMessage, initial.ShowInputMessage);
        var error = new DataDialogs.ValidationErrorPane(kit, alertContents, initial.Alert, initial.ErrorTitle, initial.ErrorMessage, initial.ShowErrorAlert);

        var view = new TabbedDialogView(
            [
                new DialogTab(texts["validation.tab.criteria"], () => criteria),
                new DialogTab(texts["validation.tab.help"], () => help),
                new DialogTab(texts["validation.tab.error"], () => error),
            ],
            () => criteria.Draft with
            {
                InputTitle = help.Title.Text ?? string.Empty,
                InputMessage = help.Message.Text ?? string.Empty,
                ShowInputMessage = help.ShowOnSelect.IsChecked == true,
                Alert = error.Chosen,
                ErrorTitle = error.Title.Text ?? string.Empty,
                ErrorMessage = error.Message.Text ?? string.Empty,
                ShowErrorAlert = error.ShowOnError.IsChecked == true,
            },
            texts);

        var draft = await dialogs.ShowAsync<Dialogs.ValidationDraft>(
            view, new DialogOptions { TitleKey = "dialog.validation.title", PreferredWidth = 720 }, ct).ConfigureAwait(true);

        if (draft is null) return;

        var rule = validationRules.Build(Canonical(draft), range);

        List<DataValidation> before = [.. sheet.Validations];

        IReadOnlyList<DataValidation> placed = before;
        foreach (var area in areas)
            placed = validationPlacement.Place(placed, area, rule is null ? null : _anchoring.Reanchored(rule, area.Start, area));
        List<DataValidation> after = [.. placed];
        sheet.Validations.Clear();
        sheet.Validations.AddRange(after);
        if (!before.SequenceEqual(after))
        {
            void Set(List<DataValidation> rules)
            {
                sheet.Validations.Clear();
                sheet.Validations.AddRange(rules);
                Context.RequestRefresh();
            }

            Context.History?.Push(new DelegateAction(
                texts["command.ledger.data.validation.title"], redo: () => Set(after), undo: () => Set(before)));
        }

        status.Report(texts[rule is null
            ? "status.tools.validationCleared"
            : "status.tools.validationSet"]);
    }

    private async Task StatisticsAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook || Context.Engine is not { } engine) return;

        var sheet = workbook.Sheets[Context.SheetIndex];

        var choice = await dialogs.ShowAsync<DataDialogs.StatisticsChoice>(
            new DataDialogs.StatisticsView(kit, probes.Statistics(workbook, Context.SheetIndex), Context.Selection.ToString(), "H1",
                references.For(Dialogs.ReferenceShape.Range), references.For(Dialogs.ReferenceShape.Cell)),
            new DialogOptions { TitleKey = "command.ledger.data.statistics.title" }, ct).ConfigureAwait(true);

        if (choice is null) return;

        if (reader.ReadLocal(workbook, choice.Input, Context.SheetIndex, Dialogs.ReferenceShape.Range) is not { } input
            || reader.ReadLocal(workbook, choice.Destination, Context.SheetIndex, Dialogs.ReferenceShape.Cell) is not { Start: var destination })
        {
            status.Report(texts["status.analysis.badReference"], NotificationSeverity.Error);
            return;
        }

        var table = probes.Statistics(workbook, Context.SheetIndex).Table(choice);

        if (table.Rows.Count == 0)
        {
            status.Report(texts["status.tools.nothing"], NotificationSeverity.Warning);
            return;
        }

        var width = table.Rows.Max(entry => entry.Values.Count) + 1;
        var output = new CellRange(destination, new CellAddress(
            Math.Min(destination.Row + table.Rows.Count - 1, CellAddress.MaxRows - 1),
            Math.Min(destination.Column + width - 1, CellAddress.MaxColumns - 1)));
        if (!guard.CanWrite(workbook, sheet, output))
        {
            status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        var before = snapshots.Capture(sheet);

        for (var row = 0; row < table.Rows.Count; row++)
        {
            var entry = table.Rows[row];

            engine.SetValue(
                new SheetCell(Context.SheetIndex, new CellAddress(destination.Row + row, destination.Column)),
                CellValue.Text(entry.Ordinal is { } ordinal ? texts.Format(entry.LabelKey, ordinal) : texts[entry.LabelKey]));

            for (var column = 0; column < entry.Values.Count; column++)
                if (!entry.Values[column].IsEmpty)
                    engine.SetValue(
                        new SheetCell(Context.SheetIndex,
                            new CellAddress(destination.Row + row, destination.Column + column + 1)),
                        entry.Values[column]);
        }

        Record(engine, sheet, before, texts["command.ledger.data.statistics.title"]);
        status.Report(texts.Format("status.tools.statistics", table.Rows.Count), NotificationSeverity.Success);
    }

    private void Record(
        Engine.Recalculation.CalculationEngine engine, Worksheet sheet, SheetSnapshot before, string description)
    {
        var after = snapshots.Capture(sheet);
        var index = Context.SheetIndex;

        Context.History?.Push(new DelegateAction(
            description,
            redo: () =>
            {
                snapshots.Restore(engine, index, after);
                Context.RequestRefresh();
            },
            undo: () =>
            {
                snapshots.Restore(engine, index, before);
                Context.RequestRefresh();
            }));

        Context.RequestRefresh();
    }

    private async Task<IReadOnlyDictionary<string, object>?> AskLiveAsync(
        string key, IReadOnlyList<FormField> fields, Action<IReadOnlyDictionary<string, object>> preview, CancellationToken ct)
    {
        if (Context.History is not { } history) return null;
        var view = new PulseOffice.UI.Controls.Panels.LivePreviewForm(new FormPromptView(texts[$"tools.{key}.explanation"], fields, texts));
        return await liveModals.EditAsync<Dictionary<string, object>>(
            history, $"panel.{key}.title", texts[$"command.ledger.data.{key}.title"], view, preview, ct).ConfigureAwait(true);
    }

    private bool Protected(Worksheet sheet)
    {
        if (!sheet.Protection.IsEnabled) return false;

        status.Report(texts["status.protection.locked"], NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
        return true;
    }

    private static IReadOnlyList<string> Headers(Worksheet sheet, CellRange range)
    {
        var headers = new List<string>();

        for (var column = range.Start.Column; column <= range.End.Column; column++)
        {
            var value = sheet.GetValue(new CellAddress(range.Start.Row, column));

            headers.Add(value.IsEmpty ? CellAddress.ColumnName(column) : value.ToString());
        }

        return headers;
    }

    private static string Camel(string name) =>
        string.Create(CultureInfo.InvariantCulture, $"{char.ToLowerInvariant(name[0])}{name[1..]}");
}
