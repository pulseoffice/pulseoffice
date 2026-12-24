using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Services;

public interface IOpenFileHolders
{
    string? HolderOf(string path, string? ownPath);
}

public sealed class SaveTargetDialogService(IFileDialogService inner, ISaveTargetResolver targets, ISaveTargetPrompt prompt, IOpenFileHolders holders) : IFileDialogService
{
    public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        inner.OpenFileAsync(title, filters, ct);

    public Task<ChosenFile?> OpenDocumentAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        inner.OpenDocumentAsync(title, filters, ct);

    public Task<ChosenFile?> OpenFileInAsync(string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) =>
        inner.OpenFileInAsync(title, filters, startFolder, ct);

    public Task<IReadOnlyList<ChosenFile>> OpenFilesAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        inner.OpenFilesAsync(title, filters, ct);

    public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        SaveFileAsync(new SaveFileRequest(title, suggestedName, filters), ct);

    public async Task<ChosenFile?> SaveFileAsync(SaveFileRequest request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        var asked = request;
        while (await inner.SaveFileAsync(asked, ct).ConfigureAwait(true) is { } chosen)
        {
            var target = targets.Resolve(chosen, asked);
            if (!Path.IsPathRooted(target.Path)) return chosen;

            if (await SettledAsync(target, ct).ConfigureAwait(true) is not { } settled)
            {
                await chosen.DisposeAsync().ConfigureAwait(true);
                return null;
            }

            var answer = request.NameOnly ? SaveTargetAnswer.Proceed : await AnswerAsync(settled, request.OwnPath, ct).ConfigureAwait(true);
            if (answer == SaveTargetAnswer.Proceed) return At(chosen, settled.Path);

            await chosen.DisposeAsync().ConfigureAwait(true);
            if (answer == SaveTargetAnswer.Cancel) return null;
            asked = request with { SuggestedName = Path.GetFileNameWithoutExtension(settled.Path) + Path.GetExtension(request.SuggestedName) };
        }

        return null;
    }

    private async Task<SaveTarget?> SettledAsync(SaveTarget target, CancellationToken ct)
    {
        if (target.Rival is not { } selected) return target;
        return await prompt.KeepsExtensionAsync(target.Path, selected, ct).ConfigureAwait(true) switch
        {
            true => target with { Rival = null },
            false => new SaveTarget(targets.WithFilter(target.Path, selected), false),
            null => null,
        };
    }

    private async Task<SaveTargetAnswer> AnswerAsync(SaveTarget target, string? ownPath, CancellationToken ct)
    {
        if (holders.HolderOf(target.Path, ownPath) is { } document)
            return await prompt.RefuseOpenDocumentAsync(target.Path, document, ct).ConfigureAwait(true);
        if (target.ReplacementConfirmed || !File.Exists(target.Path)) return SaveTargetAnswer.Proceed;
        return await prompt.ConfirmReplacementAsync(target.Path, ct).ConfigureAwait(true);
    }

    private static ChosenFile At(ChosenFile chosen, string path) => path == chosen.Path
        ? chosen
        : new ChosenFile(path, Path.GetFileName(path))
        {
            OpenRead = _ => Task.FromResult<Stream>(new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)),
            OpenWrite = _ => Task.FromResult<Stream>(File.Create(path)),
            Handle = chosen.Handle,
            Filter = chosen.Filter,
        };
}
