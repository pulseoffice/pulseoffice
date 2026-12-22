using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;

namespace PulseOffice.Shell;

public sealed record BuiltInTemplateFolder(string Path);

public interface IBuiltInTemplates
{
    string Category { get; }

    IReadOnlyList<(string Path, ModuleKind Module)> Files();

    string TitleOf(string path);

    ModuleKind? ModuleOf(string path);
}

public sealed class BuiltInTemplates(BuiltInTemplateFolder folder, ITextCatalog texts) : IBuiltInTemplates
{
    private readonly IReadOnlyDictionary<string, ModuleKind> _modules = new Dictionary<string, ModuleKind>(StringComparer.OrdinalIgnoreCase)
    {
        [".fodt"] = ModuleKind.Documents,
        [".fods"] = ModuleKind.Sheets,
        [".fodp"] = ModuleKind.Presentations,
    };

    private const string DublinCore = "http://purl.org/dc/elements/1.1/";

    public string Category => texts["template.category.builtIn"];

    public IReadOnlyList<(string Path, ModuleKind Module)> Files()
    {
        var language = Path.Combine(folder.Path, texts.Language.ToCode());
        var chosen = Directory.Exists(language) ? language : Path.Combine(folder.Path, UiLanguage.English.ToCode());
        if (!Directory.Exists(chosen)) return [];
        return [.. Directory.EnumerateFiles(chosen)
            .Select(path => (Path: path, Module: ModuleOf(path)))
            .Where(file => file.Module is not null)
            .Select(file => (file.Path, file.Module!.Value))];
    }

    public string TitleOf(string path)
    {
        using var reader = System.Xml.XmlReader.Create(path, new System.Xml.XmlReaderSettings { DtdProcessing = System.Xml.DtdProcessing.Prohibit });
        while (reader.Read())
        {
            if (reader.NodeType == System.Xml.XmlNodeType.Element && reader.LocalName == "title" && reader.NamespaceURI == DublinCore)
                return reader.ReadElementContentAsString().Trim() is { Length: > 0 } title ? title : Path.GetFileNameWithoutExtension(path);
            if (reader.NodeType == System.Xml.XmlNodeType.Element && reader.LocalName is "body" or "styles") break;
        }
        return Path.GetFileNameWithoutExtension(path);
    }

    public ModuleKind? ModuleOf(string path)
    {
        if (string.IsNullOrEmpty(path) || !_modules.TryGetValue(Path.GetExtension(path), out var module)) return null;
        var root = Path.GetFullPath(folder.Path) + Path.DirectorySeparatorChar;
        return Path.GetFullPath(path).StartsWith(root, StringComparison.Ordinal) ? module : null;
    }
}
