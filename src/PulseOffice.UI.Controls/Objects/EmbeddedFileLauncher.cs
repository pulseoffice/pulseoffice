using PulseOffice.Foundation.Diagnostics;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Objects;

public interface IEmbeddedFileLauncher
{
    Task<OperationResult<bool>> OpenAsync(ReadOnlyMemory<byte> data, string fileName, CancellationToken ct = default);

    Task<OperationResult<bool>> EditAsync(ReadOnlyMemory<byte> data, string fileName, Action<byte[]> saved, CancellationToken ct = default);
}

public interface IInAppFileOpener
{
    bool CanOpen(string path);

    Task OpenAsync(string path, CancellationToken ct = default);

    Task OpenBoundAsync(string path, CancellationToken ct = default) => OpenAsync(path, ct);
}

public sealed class EmbeddedFileLauncher(
    IShellOpener opener,
    ITemporaryFiles temporary,
    IExecutableFileTypes executables,
    IInAppFileOpener inApp,
    IExternalEditWatcher watcher) : IEmbeddedFileLauncher
{
    public async Task<OperationResult<bool>> OpenAsync(ReadOnlyMemory<byte> data, string fileName, CancellationToken ct = default)
    {
        if (Refusal(fileName) is { } refused) return refused;
        var file = await WriteAsync(data, fileName, ct).ConfigureAwait(true);
        if (!inApp.CanOpen(file)) return await opener.OpenFileAsync(file, ct).ConfigureAwait(true);
        await inApp.OpenAsync(file, ct).ConfigureAwait(true);
        return OperationResult<bool>.Ok(true);
    }

    public async Task<OperationResult<bool>> EditAsync(ReadOnlyMemory<byte> data, string fileName, Action<byte[]> saved, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(saved);
        if (Refusal(fileName) is { } refused) return refused;

        var file = await WriteAsync(data, fileName, ct).ConfigureAwait(true);
        if (inApp.CanOpen(file))
        {
            Follow(file, saved);
            await inApp.OpenBoundAsync(file, ct).ConfigureAwait(true);
            return OperationResult<bool>.Ok(true);
        }

        var opened = await opener.OpenFileAsync(file, ct).ConfigureAwait(true);
        if (opened.Succeeded) Follow(file, saved);
        return opened;
    }

    private void Follow(string file, Action<byte[]> saved) =>
        watcher.Watch(file, bytes =>
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() => saved(bytes));
            Follow(file, saved);
        });

    private OperationResult<bool>? Refusal(string fileName)
    {
        if (string.IsNullOrWhiteSpace(Path.GetFileName(fileName)))
            return OperationResult<bool>.Fail(Diagnostic.Error("OPEN005", "An embedded file without a name is not opened."));

        if (executables.CanRunCode(fileName))
            return OperationResult<bool>.Fail(Diagnostic.Error("OPEN004", "Embedded files that can run code are not opened.").With(Path.GetFileName(fileName)));

        return null;
    }

    private async Task<string> WriteAsync(ReadOnlyMemory<byte> data, string fileName, CancellationToken ct)
    {
        var file = Path.Combine(temporary.NewFolder("object-"), Path.GetFileName(fileName));
        await File.WriteAllBytesAsync(file, data.ToArray(), ct).ConfigureAwait(true);
        return file;
    }
}
