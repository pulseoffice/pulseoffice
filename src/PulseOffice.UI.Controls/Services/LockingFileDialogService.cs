using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Services;

public sealed class LockingFileDialogService(IFileDialogService inner, IInterfaceLock interfaceLock) : IFileDialogService
{
    private bool _open;

    public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Locked(() => inner.OpenFileAsync(title, filters, ct), null);

    public Task<ChosenFile?> OpenDocumentAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Locked(() => inner.OpenDocumentAsync(title, filters, ct), null);

    public Task<ChosenFile?> OpenFileInAsync(string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) =>
        Locked(() => inner.OpenFileInAsync(title, filters, startFolder, ct), null);

    public Task<IReadOnlyList<ChosenFile>> OpenFilesAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Locked(() => inner.OpenFilesAsync(title, filters, ct), []);

    public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        Locked(() => inner.SaveFileAsync(title, suggestedName, filters, ct), null);

    public Task<ChosenFile?> SaveFileAsync(SaveFileRequest request, CancellationToken ct = default) =>
        Locked(() => inner.SaveFileAsync(request, ct), null);

    private async Task<T> Locked<T>(Func<Task<T>> pick, T refused)
    {
        if (_open) return refused;
        _open = true;
        try
        {
            using (interfaceLock.Acquire())
                return await pick().ConfigureAwait(true);
        }
        finally
        {
            _open = false;
        }
    }
}
