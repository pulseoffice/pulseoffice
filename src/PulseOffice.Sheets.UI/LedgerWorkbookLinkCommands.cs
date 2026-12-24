using PulseOffice.Formats;
using PulseOffice.Localization;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Notifications;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Sheets.UI;

public sealed class LedgerWorkbookLinkCommands(
    IActiveSheetContext context,
    IDialogService dialogs,
    IStatusBarService status,
    ITextCatalog texts,
    ISpreadsheetFormatRegistry formats,
    PulseOffice.Sheets.Engine.Operations.IExternalBookLinks links,
    IWorkbookLinkRefresh refresh,
    PulseOffice.Sheets.Engine.Operations.IWorkbookCheckpoints checkpoints,
    PulseOffice.Shell.IDocumentWorkspace workspace,
    DataDialogs.LedgerDialogKit kit,
    PulseOffice.Platform.IFileDialogService files,
    PulseOffice.Shell.IFileChooserFilters choosers,
    PulseOffice.Platform.IHostSystem host,
    IWorkbookLinkConsents consents) : LedgerCommandSet(context)
{
    public IEnumerable<CommandDefinition> GetCommands() =>
    [
        Prototype("ledger.data.workbookLinks") with
        {
            IconKey = "ledger.data.workbookLinks",
            MenuPath = "data/external",
            Surface = CommandSurface.Common,
            RequiredState = DocumentState.DocumentOpen,
            ForbiddenState = DocumentState.ReadOnly,
            ReachesOutsideDocument = true,
            Execute = (_, ct) => EditAsync(ct),
        },
    ];

    private async Task EditAsync(CancellationToken ct)
    {
        if (Context.Workbook is not { } workbook) return;
        var documentPath = workspace.Active?.Path;
        if (documentPath is { Length: > 0 } && Path.GetDirectoryName(documentPath) is { Length: > 0 } folder
            && links.Uses(workbook).Any(use => Path.IsPathRooted(use.Target) && string.Equals(Path.GetDirectoryName(Path.GetFullPath(use.Target)), Path.GetFullPath(folder), host.PathComparison)))
            Checkpointed(checkpoints, texts["history.workbookLinks.source"], () => links.Localize(workbook, folder, host.PathComparison));
        var choice = await dialogs.ShowAsync<DataDialogs.WorkbookLinkChoice>(
            new DataDialogs.WorkbookLinksView(kit, links.Uses(workbook), BrowseAsync, use => State(workbook, use, documentPath), workbook.ExternalBooks.Updates),
            new DialogOptions { TitleKey = "command.ledger.data.workbookLinks.title" }, ct).ConfigureAwait(true);
        if (choice is null) return;
        if (choice.Updates != workbook.ExternalBooks.Updates)
            Checkpointed(checkpoints, texts["history.workbookLinks.updates"], () => (workbook.ExternalBooks.Updates = choice.Updates) == choice.Updates);

        switch (choice.Action)
        {
            case DataDialogs.WorkbookLinkAction.Update:
                await UpdateAsync(workbook, [choice.Target], ct).ConfigureAwait(true);
                break;
            case DataDialogs.WorkbookLinkAction.UpdateAll:
                await UpdateAsync(workbook, [.. links.Uses(workbook).Select(use => use.Target)], ct).ConfigureAwait(true);
                break;
            case DataDialogs.WorkbookLinkAction.Break:
                var broken = Checkpointed(checkpoints, texts["history.workbookLinks.break"], () => links.Break(workbook, choice.Target));
                status.Report(texts.Format("workbookLinks.broken", broken), NotificationSeverity.Success);
                break;
            case DataDialogs.WorkbookLinkAction.ChangeSource:
                Checkpointed(checkpoints, texts["history.workbookLinks.source"], () => links.ChangeSource(workbook, choice.Target, choice.Replacement!));
                await UpdateAsync(workbook, [choice.Replacement!], ct).ConfigureAwait(true);
                break;
        }
        if (workbook.ExternalBooks.Updates == WorkbookLinkUpdates.Always)
            consents.Grant(documentPath, links.Uses(workbook).Select(use => use.Target));
        Context.RequestRefresh();
    }

    private string State(Workbook workbook, PulseOffice.Sheets.Engine.Operations.ExternalBookUse use, string? documentPath) =>
        !refresh.Exists(use.Target, documentPath) ? texts["workbookLinks.state.missing"]
        : workbook.ExternalBooks.Find(use.Target) is { } book && book.Sheets.Any(sheet => sheet.Cells.Count > 0) ? texts["workbookLinks.state.read"]
        : texts["workbookLinks.state.unread"];

    private async Task UpdateAsync(Workbook workbook, IReadOnlyList<string> targets, CancellationToken ct)
    {
        var path = workspace.Active?.Path;
        var before = Context.Engine is not null ? checkpoints.Capture(workbook) : null;
        var updated = new List<string>();
        var failed = new List<string>();
        foreach (var target in targets)
            ((await refresh.RefreshAsync(workbook, target, path, ct).ConfigureAwait(true)) == WorkbookLinkState.Updated ? updated : failed).Add(target);
        if (updated.Count > 0 && Context.Engine is { } engine && Context.History is { } history && before is not null && ReferenceEquals(Context.Workbook, workbook))
        {
            engine.RecalculateAll();
            var after = checkpoints.Capture(workbook);
            history.Push(new PulseOffice.Document.Commands.DelegateAction(texts["history.workbookLinks.update"],
                redo: () => checkpoints.Restore(engine, workbook, after),
                undo: () => checkpoints.Restore(engine, workbook, before)));
        }
        Context.RequestRefresh();
        if (failed.Count > 0) status.Report(texts.Format("workbookLinks.unreadable", string.Join(", ", failed)), NotificationSeverity.Error);
        if (updated.Count > 0) status.Report(texts.Format("workbookLinks.updated", string.Join(", ", updated)), NotificationSeverity.Success);
    }

    private async Task<string?> BrowseAsync(CancellationToken ct)
    {
        await using var chosen = await files.OpenFileAsync(
            texts["workbookLinks.browse.title"],
            choosers.WithAllSupported([.. formats.ReadableFormats.Select(format =>
                new PulseOffice.Platform.FileFilter(format.DisplayName, [.. format.Extensions.Select(item => "*" + item)]))]),
            ct).ConfigureAwait(true);
        if (chosen?.Path is not { Length: > 0 } path) return null;
        var folder = workspace.Active?.Path is { Length: > 0 } document ? Path.GetDirectoryName(document) : null;
        return folder is not null && string.Equals(Path.GetDirectoryName(path), folder, host.PathComparison) ? Path.GetFileName(path) : path;
    }
}
