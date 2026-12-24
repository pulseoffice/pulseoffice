using System.Text.Json;
using System.Text.Json.Nodes;

namespace PulseOffice.UI.Commands.Shortcuts;

public interface IShortcutFile
{
    string Write(IReadOnlyDictionary<string, string?> customizations);

    IReadOnlyDictionary<string, string?>? Read(string text);
}

public sealed class ShortcutFile : IShortcutFile
{
    private const string FormatName = "pulseoffice-shortcuts";
    private const int FormatVersion = 1;

    private readonly GestureChordParser _parser = new();

    public string Write(IReadOnlyDictionary<string, string?> customizations)
    {
        ArgumentNullException.ThrowIfNull(customizations);

        var bindings = new JsonObject();
        foreach (var (id, gesture) in customizations.OrderBy(pair => pair.Key, StringComparer.Ordinal))
            bindings[id] = gesture is null ? null : JsonValue.Create(gesture);

        var root = new JsonObject { ["format"] = FormatName, ["version"] = FormatVersion, ["bindings"] = bindings };
        return root.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
    }

    public IReadOnlyDictionary<string, string?>? Read(string text)
    {
        ArgumentNullException.ThrowIfNull(text);

        JsonNode? root;
        try
        {
            using var parsed = JsonDocument.Parse(text, new JsonDocumentOptions { AllowDuplicateProperties = false });
            root = JsonNode.Parse(parsed.RootElement.GetRawText());
        }
        catch (JsonException)
        {
            return null;
        }

        if (root is not JsonObject document) return null;
        if (document["format"] is not JsonValue format || !format.TryGetValue<string>(out var name) || name != FormatName) return null;
        if (document["bindings"] is not JsonObject bindings) return null;

        var result = new Dictionary<string, string?>(StringComparer.Ordinal);
        foreach (var (id, node) in bindings)
        {
            if (node is null) result[id] = null;
            else if (node is JsonValue value && value.TryGetValue<string>(out var gesture) && _parser.Parse(gesture) is { } chord)
                result[id] = chord.Canonical();
        }

        return result;
    }
}
