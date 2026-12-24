using Avalonia.Controls;
using Avalonia.Platform.Storage;
using PulseOffice.Platform;

namespace PulseOffice.UI.Controls.Services;

public sealed class AvaloniaFileDialogService(Func<TopLevel?> topLevel, IHostSystem host, Func<string?> startFolder, FileDialogStartFolder starts) : IFileDialogService
{
    public AvaloniaFileDialogService(Func<TopLevel?> topLevel, IHostSystem host, Func<string?> startFolder) : this(topLevel, host, startFolder, new FileDialogStartFolder())
    {
    }

    public Task<ChosenFile?> OpenFileAsync(
        string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default) =>
        OpenSingleAsync(title, filters, startFolder(), ct);

    public Task<ChosenFile?> OpenFileInAsync(
        string title, IReadOnlyList<FileFilter> filters, string startFolder, CancellationToken ct = default) =>
        OpenSingleAsync(title, filters, startFolder, ct);

    private async Task<ChosenFile?> OpenSingleAsync(
        string title, IReadOnlyList<FileFilter> filters, string? folder, CancellationToken ct)
    {
        var provider = Provider();
        if (provider is null) return null;

        var result = await provider.OpenFilePickerWithResultAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = false,
            SuggestedStartLocation = await StartLocation(provider, folder).ConfigureAwait(true),
            FileTypeFilter = [.. filters.Select(ToOpenFileType)],
        }).ConfigureAwait(true);

        return result.Files.Count == 0 ? null
            : Remembered(Wrap(result.Files[0])) with { Filter = filters.FirstOrDefault(filter => filter.Name == result.SelectedFileType?.Name) };
    }

    public async Task<IReadOnlyList<ChosenFile>> OpenFilesAsync(
        string title, IReadOnlyList<FileFilter> filters, CancellationToken ct = default)
    {
        var provider = Provider();
        if (provider is null) return [];

        var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = title,
            AllowMultiple = true,
            SuggestedStartLocation = await StartLocation(provider).ConfigureAwait(true),
            FileTypeFilter = [.. filters.Select(ToOpenFileType)],
        }).ConfigureAwait(true);

        return [.. files.Select(Wrap).Select(Remembered)];
    }

    public async Task<ChosenFile?> SaveFileAsync(
        string title, string suggestedName, IReadOnlyList<FileFilter> filters,
        CancellationToken ct = default)
    {
        var provider = Provider();
        if (provider is null) return null;

        var marked = host.IsLinux;
        var choices = filters.Select(filter => ToFileType(filter, marked)).ToList();
        var result = await provider.SaveFilePickerWithResultAsync(new FilePickerSaveOptions
        {
            Title = title,
            SuggestedFileName = suggestedName,
            SuggestedStartLocation = await StartLocation(provider).ConfigureAwait(true),
            DefaultExtension = marked ? PendingExtension : filters.FirstOrDefault()?.Extensions.FirstOrDefault()?.TrimStart('*', '.'),
            FileTypeChoices = choices,
        }).ConfigureAwait(true);

        if (result.File is not { } file) return null;
        var chosen = Remembered(Wrap(file)) with { Filter = filters.FirstOrDefault(filter => filter.Name == result.SelectedFileType?.Name) };
        if (Path.GetExtension(chosen.Path) != "." + PendingExtension) return chosen;
        return chosen with
        {
            Path = Path.ChangeExtension(chosen.Path, null),
            Name = Path.ChangeExtension(chosen.Name, null),
            ExtensionPending = true,
        };
    }

    private const string PendingExtension = "pulseoffice-name-without-extension";

    private IStorageProvider? Provider() => topLevel()?.StorageProvider;

    private Task<IStorageFolder?> StartLocation(IStorageProvider provider) => StartLocation(provider, startFolder());

    private async Task<IStorageFolder?> StartLocation(IStorageProvider provider, string? folder) =>
        starts.Choose(folder) is { } chosen
            ? await provider.TryGetFolderFromPathAsync(chosen).ConfigureAwait(true)
            : null;

    private ChosenFile Remembered(ChosenFile file)
    {
        starts.Used(file.Path);
        return file;
    }

    private readonly DocumentNamePatterns _patterns = new();

    private FilePickerFileType ToOpenFileType(FileFilter filter) => host.IsLinux
        ? new(filter.Name) { Patterns = [.. filter.Extensions.SelectMany(_patterns.WithoutOwnerFiles)] }
        : ToFileType(filter, false);

    private static FilePickerFileType ToFileType(FileFilter filter, bool marked) =>
        new(filter.Name) { Patterns = [.. filter.Extensions.Select(Pattern), .. marked ? new[] { PendingExtension } : []] };

    private static string Pattern(string extension) => extension.TrimStart('*', '.') is { Length: > 0 } bare ? "*." + bare : "*";

    private static ChosenFile Wrap(IStorageFile file) =>
        new(file.TryGetLocalPath() ?? file.Name, file.Name)
        {
            OpenRead = async _ => await file.OpenReadAsync().ConfigureAwait(true),
            OpenWrite = async _ => await file.OpenWriteAsync().ConfigureAwait(true),

            Handle = file as IAsyncDisposable,
        };
}
