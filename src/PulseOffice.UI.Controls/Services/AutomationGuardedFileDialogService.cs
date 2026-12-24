using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Controls.Notifications;

namespace PulseOffice.UI.Controls.Services;

public interface IAutomationStartedCommands
{
    bool AnyRunning { get; }

    Task Track(Task running);
}

public sealed class AutomationStartedCommands : IAutomationStartedCommands
{
    private int _running;

    public bool AnyRunning => Volatile.Read(ref _running) > 0;

    public async Task Track(Task running)
    {
        ArgumentNullException.ThrowIfNull(running);
        Interlocked.Increment(ref _running);
        try
        {
            await running.ConfigureAwait(true);
        }
        finally
        {
            Interlocked.Decrement(ref _running);
        }
    }
}

public sealed class AutomationGuardedFileDialogService(IFileDialogService inner, IAutomationStartedCommands automation, IStatusBarService status, ITextCatalog texts) : IFileDialogService
{
    public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Allowed() ? inner.OpenFileAsync(title, filters, ct) : Task.FromResult<ChosenFile?>(null);

    public Task<ChosenFile?> OpenDocumentAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Allowed() ? inner.OpenDocumentAsync(title, filters, ct) : Task.FromResult<ChosenFile?>(null);

    public Task<ChosenFile?> OpenFileInAsync(string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) =>
        Allowed() ? inner.OpenFileInAsync(title, filters, startFolder, ct) : Task.FromResult<ChosenFile?>(null);

    public Task<IReadOnlyList<ChosenFile>> OpenFilesAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Allowed() ? inner.OpenFilesAsync(title, filters, ct) : Task.FromResult<IReadOnlyList<ChosenFile>>([]);

    public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Allowed() ? inner.SaveFileAsync(title, suggestedName, filters, ct) : Task.FromResult<ChosenFile?>(null);

    public Task<ChosenFile?> SaveFileAsync(SaveFileRequest request, CancellationToken ct = default) =>
        Allowed() ? inner.SaveFileAsync(request, ct) : Task.FromResult<ChosenFile?>(null);

    private bool Allowed()
    {
        if (!automation.AnyRunning) return true;
        status.Report(texts["status.fileDialog.automation"], NotificationSeverity.Warning);
        return false;
    }
}
