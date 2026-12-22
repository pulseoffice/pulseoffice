using PulseOffice.Agent.Hosting;
using PulseOffice.Localization;
using PulseOffice.Scripting;

namespace PulseOffice.Agent.UI;

public interface IAgentToolTitles
{
    string Of(string tool, string? title);
}

public sealed class AgentToolTitles(ITextCatalog texts, IAgentScriptCatalog catalog, IAgentModuleNames modules) : IAgentToolTitles
{
    private IReadOnlyDictionary<string, string>? _catalogKeys;

    public string Of(string tool, string? title)
    {
        ArgumentNullException.ThrowIfNull(tool);
        var key = $"agent.tool.{tool}";
        if (texts.Contains(key)) return texts[key];
        if (CatalogKeys().TryGetValue(tool, out var catalogKey) && texts.Contains(catalogKey)) return texts[catalogKey];
        return title is { Length: > 0 } && title != tool ? title : tool;
    }

    private IReadOnlyDictionary<string, string> CatalogKeys() => _catalogKeys ??= Build();

    private Dictionary<string, string> Build()
    {
        var keys = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var root in catalog.Catalog.Roots)
        {
            var prefix = $"{modules.Prefix(root.Module)}_{root.Name}_";
            var type = (root.TypeName ?? root.Name).ToLowerInvariant();
            keys.TryAdd(prefix + "properties", $"api.{type}.readProperties.title");
            foreach (var member in root.Members.Where(member => member.Kind == ApiSymbolKind.Method))
                keys.TryAdd(prefix + member.Name, $"api.{type}.{member.Name}.title");
        }
        return keys;
    }
}
