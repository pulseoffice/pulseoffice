using Avalonia.Controls;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Services;

public sealed class PortalFileDialogService(
    IFileDialogService inner, IPortalFileChooser portal, PortalRequestNaming naming, Func<TopLevel?> window, ILogger<PortalFileDialogService> log,
    PulseOffice.Localization.ITextCatalog texts) : IFileDialogService
{
    private bool _failed;

    public Task<ChosenFile?> OpenFileAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        ChooseAsync(title, filters, null, () => inner.OpenFileAsync(title, filters, ct), ct);

    public Task<ChosenFile?> OpenDocumentAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        ChooseAsync(title, filters, texts["dialog.open.readOnlyChoice"], () => inner.OpenDocumentAsync(title, filters, ct), ct);

    private async Task<ChosenFile?> ChooseAsync(string title, IReadOnlyList<FileFilter> filters, string? readOnlyChoice, Func<Task<ChosenFile?>> fallback, CancellationToken ct)
    {
        if (_failed || !portal.IsAvailable) return await fallback().ConfigureAwait(true);
        PortalOpenResult? answer;
        try
        {
            answer = await portal.OpenFileAsync(new PortalOpenRequest(Parent(), title,
                [.. filters.Select(filter => new PortalFilter(filter.Name, naming.Patterns(filter)))], Multiple: false)
            {
                ReadOnlyChoiceLabel = readOnlyChoice,
            }, ct).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _failed = true;
            log.LogWarning(ex, "The desktop portal file chooser failed; falling back to the toolkit dialog");
            return await fallback().ConfigureAwait(true);
        }
        if (answer is not { Paths: [var path, ..] }) return null;
        return new ChosenFile(path, Path.GetFileName(path))
        {
            OpenRead = _ => Task.FromResult<Stream>(File.OpenRead(path)),
            OpenWrite = _ => Task.FromResult<Stream>(File.Create(path)),
            ReadOnlyRequested = answer.ReadOnly,
            Filter = filters.FirstOrDefault(filter => string.Equals(filter.Name, answer.FilterName, StringComparison.Ordinal)),
        };
    }

    public Task<ChosenFile?> OpenFileInAsync(string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) =>
        inner.OpenFileInAsync(title, filters, startFolder, ct);

    public Task<IReadOnlyList<ChosenFile>> OpenFilesAsync(string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        inner.OpenFilesAsync(title, filters, ct);

    public Task<ChosenFile?> SaveFileAsync(string title, string suggestedName, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        inner.SaveFileAsync(title, suggestedName, filters, ct);

    public Task<ChosenFile?> SaveFileAsync(SaveFileRequest request, CancellationToken ct = default) =>
        inner.SaveFileAsync(request, ct);

    private string Parent() =>
        window()?.TryGetPlatformHandle() is { HandleDescriptor: "XID" } handle ? $"x11:{handle.Handle:x}" : string.Empty;
}
