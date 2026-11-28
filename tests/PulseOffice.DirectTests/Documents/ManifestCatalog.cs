using System.Text.Json;

namespace PulseOffice.DirectTests.Documents;

public interface IManifestCatalog
{
    IReadOnlyList<DocumentManifest> Select(string group);
}

public sealed class ManifestCatalog(DirectTestSettings settings) : IManifestCatalog
{
    public IReadOnlyList<DocumentManifest> Select(string group)
    {
        if (!Directory.Exists(settings.DocumentsRoot))
            throw new DirectoryNotFoundException(
                $"{settings.DocumentsRoot} does not exist: generate the documents first with './pulse-cmd.py direct generate' (tools/direct-tests/generate.py).");
        var groupFolder = Path.Combine(settings.DocumentsRoot, group);
        if (!Directory.Exists(groupFolder)) return [];
        var selected = Directory.EnumerateFiles(groupFolder, "*.json", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(Load)
            .Where(manifest => settings.Category is null || settings.Category.Contains(manifest.Category))
            .Where(manifest => settings.Format is null || settings.Format.Contains(manifest.Format))
            .Where(manifest => settings.Files is null || settings.Files.Contains(manifest.Id))
            .Where(manifest => System.IO.File.Exists(Path.Combine(settings.DocumentsRoot, manifest.File)));
        return (settings.Limit is { } limit ? selected.Take(limit) : selected).ToList();
    }

    private static DocumentManifest Load(string path) =>
        JsonSerializer.Deserialize<DocumentManifest>(System.IO.File.ReadAllText(path))
        ?? throw new InvalidDataException($"{path} is not a manifest");
}
