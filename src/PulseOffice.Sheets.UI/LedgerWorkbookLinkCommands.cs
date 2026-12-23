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
    PulseOffice.Sheets.Engine.Operations.IWorkbookCheckpoints checkpoints,
    PulseOffice.Shell.IDocumentWorkspace workspace,
    DataDialogs.LedgerDialogKit kit,
    PulseOffice.Platform.IFileDialogService files,
    PulseOffice.Shell.IFileChooserFilters choosers) : LedgerCommandSet(context)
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
        var choice = await dialogs.ShowAsync<DataDialogs.WorkbookLinkChoice>(
            new DataDialogs.WorkbookLinksView(kit, links.Uses(workbook), BrowseAsync),
            new DialogOptions { TitleKey = "command.ledger.data.workbookLinks.title" }, ct).ConfigureAwait(true);
        if (choice is null) return;

        switch (choice.Action)
        {
            case DataDialogs.WorkbookLinkAction.Update:
                await UpdateAsync(workbook, choice.Target, ct).ConfigureAwait(true);
                break;
            case DataDialogs.WorkbookLinkAction.Break:
                var broken = Checkpointed(checkpoints, texts["history.workbookLinks.break"], () => links.Break(workbook, choice.Target));
                status.Report(texts.Format("workbookLinks.broken", broken), NotificationSeverity.Success);
                break;
            case DataDialogs.WorkbookLinkAction.ChangeSource:
                Checkpointed(checkpoints, texts["history.workbookLinks.source"], () => links.ChangeSource(workbook, choice.Target, choice.Replacement!));
                await UpdateAsync(workbook, choice.Replacement!, ct).ConfigureAwait(true);
                break;
        }
        Context.RequestRefresh();
    }

    private async Task UpdateAsync(Workbook workbook, string target, CancellationToken ct)
    {
        var path = PathOf(target);
        PulseOffice.Foundation.Diagnostics.OperationResult<Workbook>? read = null;
        try
        {
            read = await Task.Run(() =>
            {
                using var stream = File.OpenRead(path);
                return formats.Read(path, stream);
            }, ct).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            read = null;
        }
        if (read is not { Succeeded: true, Value: { } source })
        {
            status.Report(texts.Format("workbookLinks.unreadable", target), NotificationSeverity.Error);
            return;
        }
        Checkpointed(checkpoints, texts["history.workbookLinks.update"], () =>
        {
            links.Update(workbook, target, source);
            Context.Engine?.RecalculateAll();
            return true;
        });
        Context.RequestRefresh();
        status.Report(texts.Format("workbookLinks.updated", target), NotificationSeverity.Success);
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
        return folder is not null && string.Equals(Path.GetDirectoryName(path), folder, StringComparison.Ordinal) ? Path.GetFileName(path) : path;
    }

    private string PathOf(string target)
    {
        if (Uri.TryCreate(target, UriKind.Absolute, out var uri) && uri.IsFile) return uri.LocalPath;
        if (Path.IsPathRooted(target)) return target;
        var folder = workspace.Active?.Path is { Length: > 0 } document ? Path.GetDirectoryName(document) : null;
        return folder is null ? Path.GetFullPath(target) : Path.GetFullPath(Path.Combine(folder, target));
    }
}
