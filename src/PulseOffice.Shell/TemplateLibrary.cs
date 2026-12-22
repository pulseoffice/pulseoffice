using Microsoft.Extensions.Logging;
using PulseOffice.Foundation.Modules;
using PulseOffice.Printing;

namespace PulseOffice.Shell;

public sealed record TemplateEntry(string Path, string Name, ModuleKind Module, DateTime Modified, string? Category = null, bool BuiltIn = false);

public interface ITemplateLibrary
{
    string Folder { get; }

    IReadOnlyList<string> Extensions { get; }

    IReadOnlyList<TemplateEntry> Entries();

    IDocumentOperations? ModuleFor(string path);

    bool IsTemplate(string path);

    IPrintableDocument? FirstPages(TemplateEntry entry);
}

public sealed class TemplateLibrary(
    IDocumentOperationsCatalog operations,
    Settings.IUserDataPaths paths,
    IRecentDocuments recent,
    IBuiltInTemplates builtIns,
    ILogger<TemplateLibrary> logger) : ITemplateLibrary
{
    public const int PreviewCapacity = 64;

    private readonly Dictionary<string, (DateTime Modified, IPrintableDocument? Preview)> _previews = new(StringComparer.Ordinal);

    private readonly LinkedList<string> _previewOrder = [];

    public string Folder => paths.Configuration("templates");

    public IReadOnlyList<string> Extensions =>
        [.. operations.All.SelectMany(ExtensionsOf).Select(extension => "." + extension)];

    public IReadOnlyList<TemplateEntry> Entries()
    {
        try
        {
            var stored = Directory.Exists(Folder)
                ? Directory.EnumerateFiles(Folder).Select(path => (Path: path, Category: (string?)null))
                    .Concat(Directory.EnumerateDirectories(Folder).SelectMany(folder => Directory.EnumerateFiles(folder)
                        .Select(path => (Path: path, Category: (string?)System.IO.Path.GetFileName(folder)))))
                    .ToList()
                : [];
            var known = new HashSet<string>(stored.Select(file => System.IO.Path.GetFullPath(file.Path)), StringComparer.Ordinal);
            var files = stored.Concat(recent.Items
                .Where(item => IsTemplate(item.Path) && File.Exists(item.Path) && known.Add(System.IO.Path.GetFullPath(item.Path)))
                .Select(item => (Path: item.Path, Category: (string?)null)));
            var bundled = builtIns.Files().Select(file => new TemplateEntry(
                file.Path, builtIns.TitleOf(file.Path), file.Module, File.GetLastWriteTime(file.Path), builtIns.Category, BuiltIn: true));
            return [.. bundled.Concat(files
                .Select(file => (file.Path, file.Category, Module: ModuleFor(file.Path)))
                .Where(found => found.Module is not null)
                .Select(found => new TemplateEntry(
                    found.Path, System.IO.Path.GetFileNameWithoutExtension(found.Path), found.Module!.Module, File.GetLastWriteTime(found.Path),
                    found.Category))
                .OrderBy(entry => entry.Category ?? string.Empty, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(entry => entry.Name, StringComparer.CurrentCultureIgnoreCase))];
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            logger.LogWarning(ex, "Could not list the templates folder");
            return [];
        }
    }

    public IDocumentOperations? ModuleFor(string path) =>
        operations.All.FirstOrDefault(module => ExtensionsOf(module).Any(extension =>
            string.Equals(System.IO.Path.GetExtension(path), "." + extension, StringComparison.OrdinalIgnoreCase)))
        ?? (builtIns.ModuleOf(path) is { } bundled ? operations.All.FirstOrDefault(module => module.Module == bundled) : null);

    public bool IsTemplate(string path) => !string.IsNullOrEmpty(path) && ModuleFor(path) is not null;

    public IPrintableDocument? FirstPages(TemplateEntry entry)
    {
        ArgumentNullException.ThrowIfNull(entry);

        if (_previews.TryGetValue(entry.Path, out var cached) && cached.Modified == entry.Modified) return cached.Preview;

        IPrintableDocument? preview = null;
        try
        {
            preview = ModuleFor(entry.Path)?.PreviewFile(entry.Path) is { PageCount: > 0 } built ? built : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or InvalidDataException or InvalidOperationException or FormatException or System.Xml.XmlException)
        {
            logger.LogWarning(ex, "Could not render a preview of template {Template}", entry.Name);
        }

        Remember(entry, preview);
        return preview;
    }

    private void Remember(TemplateEntry entry, IPrintableDocument? preview)
    {
        if (_previews.Remove(entry.Path)) _previewOrder.Remove(entry.Path);

        while (_previews.Count >= PreviewCapacity && _previewOrder.First is { } oldest)
        {
            _previews.Remove(oldest.Value);
            _previewOrder.RemoveFirst();
        }

        _previews[entry.Path] = (entry.Modified, preview);
        _previewOrder.AddLast(entry.Path);
    }

    private IEnumerable<string> ExtensionsOf(IDocumentOperations module) =>
        module.OfficeTemplateExtension is { } office ? [module.TemplateExtension, office] : [module.TemplateExtension];
}
