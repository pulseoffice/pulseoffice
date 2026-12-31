using PulseOffice.UI.Controls.Notifications;
using PulseOffice.Document.Commands;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerSheetToolsCommands(
    IActiveSheetContext context,
    ISheetOutline outline,
    ISheetSnapshots snapshots,
    PulseOffice.UI.Controls.Popovers.IPopoverService popovers,
    IStatusBarService status,
    ITextCatalog texts,
    ILedgerPlaceNavigation? places = null,
    ILedgerCommentProtection? commentProtection = null) : LedgerCommandSet(context)
{
    private readonly ILedgerCommentProtection _commentProtection = commentProtection ?? new LedgerCommentProtection(status, texts);
    private readonly ILedgerPlaceNavigation _places = places ?? new LedgerPlaceNavigation(new NameBoxResolver());

    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Change("ledger.break.insertRow", "sheet/breaks", sheet =>
            sheet.RowBreaks.Add(Context.Selection.Start.Row),
            sheet => !sheet.RowBreaks.Contains(Context.Selection.Start.Row)),

        Change("ledger.break.insertColumn", "sheet/breaks", sheet =>
            sheet.ColumnBreaks.Add(Context.Selection.Start.Column),
            sheet => !sheet.ColumnBreaks.Contains(Context.Selection.Start.Column)),

        Change("ledger.break.removeRow", "sheet/breaks", sheet =>
            sheet.RowBreaks.Remove(Context.Selection.Start.Row),
            sheet => sheet.RowBreaks.Contains(Context.Selection.Start.Row)) with { Irreversible = true },

        Change("ledger.break.removeColumn", "sheet/breaks", sheet =>
            sheet.ColumnBreaks.Remove(Context.Selection.Start.Column),
            sheet => sheet.ColumnBreaks.Contains(Context.Selection.Start.Column)) with { Irreversible = true },

        Change("ledger.comment.toggleShown", "sheet/comments", sheet =>
        {
            var address = Context.Selection.Start;
            if (!sheet.Comments.TryGetValue(address, out var comment)) return false;
            sheet.Comments[address] = comment with { IsAlwaysVisible = !comment.IsAlwaysVisible };
            return true;
        }, sheet => sheet.Comments.ContainsKey(Context.Selection.Start)) with
        {
            ContextPaths = ["cell/notes"],
            Surface = CommandSurface.Advanced | CommandSurface.ContextMenu,
            CheckedWhen = _ => Context.Workbook is { } workbook
                && workbook.Sheets[Context.SheetIndex].Comments.TryGetValue(Context.Selection.Start, out var shown)
                && shown.IsAlwaysVisible,
        },

        Change("ledger.comment.showAll", "sheet/comments", sheet =>
        {
            foreach (var address in sheet.Comments.Keys.ToList())
                sheet.Comments[address] = sheet.Comments[address] with { IsAlwaysVisible = true };

            return sheet.Comments.Count > 0;
        }, sheet => sheet.Comments.Count > 0),

        Change("ledger.comment.hideAll", "sheet/comments", sheet =>
        {
            foreach (var address in sheet.Comments.Keys.ToList())
                sheet.Comments[address] = sheet.Comments[address] with { IsAlwaysVisible = false };

            return sheet.Comments.Count > 0;
        }, sheet => sheet.Comments.Count > 0),

        Change("ledger.comment.deleteAll", "sheet/comments", sheet =>
        {
            if (sheet.Comments.Count == 0) return false;

            var removed = sheet.Comments.Count;
            sheet.Comments.Clear();
            status.Report(texts.Format("status.comments.removedAll", removed));
            return true;
        }, sheet => sheet.Comments.Count > 0) with { Irreversible = true },

        Change("ledger.outline.auto", "data/outline", sheet =>
        {
            var groups = outline.Detect(sheet, Context.Selection);

            if (groups.Rows.Count + groups.Columns.Count == 0)
            {
                status.Report(texts["status.outline.none"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Warning);
                return false;
            }

            foreach (var group in groups.Rows) sheet.RowGroups.Add(group);
            foreach (var group in groups.Columns) sheet.ColumnGroups.Add(group);
            return true;
        }),

        Change("ledger.outline.clear", "data/outline", sheet =>
        {
            if (sheet.RowGroups.Count == 0 && sheet.ColumnGroups.Count == 0) return false;

            sheet.RowGroups.Clear();
            sheet.ColumnGroups.Clear();
            return true;
        }, sheet => sheet.RowGroups.Count > 0 || sheet.ColumnGroups.Count > 0),
    ];

    public IEnumerable<CommandDefinition> GetDialogCommands() =>
    [
        Prototype("ledger.worksheet.goTo") with
        {
            MenuPath = "sheet/navigate",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.Workbook is { Sheets.Count: > 1 },
            Execute = (_, ct) => GoToAsync(ct),
        },
        Prototype("ledger.edit.goToReference") with
        {
            MenuPath = "edit/find",
            DefaultGesture = "Ctrl+G",
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            EnabledWhen = _ => Context.HasTarget,
            Execute = (_, ct) => GoToReferenceAsync(ct),
        },
    ];

    private CommandDefinition Change(
        string id, string menuPath, Func<Worksheet, bool> change, Func<Worksheet, bool>? enabled = null) =>
        Prototype(id) with
        {
            MenuPath = menuPath,
            Surface = CommandSurface.Advanced,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            EnabledWhen = _ => Context.Workbook is { } workbook
                && (enabled?.Invoke(workbook.Sheets[Context.SheetIndex]) ?? true),
            Execute = (_, _) =>
            {
                Apply(id, change);
                return Task.CompletedTask;
            },
        };

    private void Apply(string id, Func<Worksheet, bool> change)
    {
        if (Context.Workbook is not { } workbook) return;
        if (Context.Engine is not { } engine) return;

        var sheetIndex = Context.SheetIndex;
        var sheet = workbook.Sheets[sheetIndex];
        if (id.StartsWith("ledger.comment.", StringComparison.Ordinal))
        {
            if (_commentProtection.Refuses(sheet)) return;
        }
        else if (sheet.Protection.IsEnabled)
        {
            status.Report(texts["status.protection.format"], PulseOffice.UI.Controls.Notifications.NotificationSeverity.Error, LedgerRemedies.UnprotectSheet);
            return;
        }

        var before = snapshots.Capture(sheet);

        if (!change(sheet)) return;

        var after = snapshots.Capture(sheet);

        Context.History?.Push(new DelegateAction(
            texts[$"command.{id}.title"],
            redo: () => snapshots.Restore(engine, sheetIndex, after),
            undo: () => snapshots.Restore(engine, sheetIndex, before)));

        Context.RequestRefresh();
    }

    private async Task GoToAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;

        var names = workbook.Sheets.Select(sheet => sheet.Name).ToList();

        var form = new FormPromptView(
            texts["sheet.goTo.explanation"],
            [new ChoiceField("sheet", texts["sheet.goTo.label"], names, Context.SheetIndex)],
            texts);

        var values = await popovers.ShowAsync<Dictionary<string, object>>(
            form, new DialogOptions { TitleKey = "command.ledger.worksheet.goTo.title" }, ct)
            .ConfigureAwait(true);

        if (values is null) return;

        var index = Math.Clamp(
            (int)Convert.ToInt64(values["sheet"], System.Globalization.CultureInfo.InvariantCulture), 0, names.Count - 1);

        Context.SelectSheet(index);
        status.Report(names[index]);
    }

    private async Task GoToReferenceAsync(CancellationToken ct)
    {
        if (Context.Workbook is null) return;

        var form = new FormPromptView(
            texts["sheet.goToReference.explanation"],
            [new TextField("reference", texts["sheet.goToReference.label"], string.Join(';', Context.Areas))],
            texts);

        var values = await popovers.ShowAsync<Dictionary<string, object>>(
            form, new DialogOptions { TitleKey = "command.ledger.edit.goToReference.title" }, ct)
            .ConfigureAwait(true);

        if (values?["reference"] is not string reference) return;
        if (!_places.GoTo(Context, reference.Trim()))
            status.Report(texts.Format("sheet.goToReference.invalid", reference.Trim()), NotificationSeverity.Error);
    }
}
