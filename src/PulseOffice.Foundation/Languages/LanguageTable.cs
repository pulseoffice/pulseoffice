using System.Globalization;
using System.Resources;
using System.Text.Json;

namespace PulseOffice.Foundation.Languages;

public interface ILanguageTable
{
    IReadOnlyList<LanguageDefinition> All { get; }

    LanguageDefinition? Find(string? tag);

    LanguageDefinition? For(CultureInfo culture);

    LanguageDefinition? Nearest(string? tag);
}

public sealed class LanguageTable : ILanguageTable
{
    private const string ResourceName = "PulseOffice.Foundation.Languages.json";

    private static readonly Lazy<LanguageTable> Loaded = new(() => new LanguageTable());

    private readonly Dictionary<string, LanguageDefinition> _byTag = new(StringComparer.OrdinalIgnoreCase);

    public LanguageTable()
    {
        using var stream = typeof(LanguageTable).Assembly.GetManifestResourceStream(ResourceName)
            ?? throw new MissingManifestResourceException($"Missing resource {ResourceName}.");
        using var document = JsonDocument.Parse(stream);
        var rules = document.RootElement.GetProperty("pluralRules").EnumerateObject().ToDictionary(
            rule => rule.Name,
            rule => new Lazy<IPluralRule>(Rule(rule.Value)));
        All = [.. document.RootElement.GetProperty("languages").EnumerateArray().Select(entry => Read(entry, rules))];
        foreach (var definition in All)
        {
            _byTag[definition.Tag] = definition;
            foreach (var alias in definition.Aliases) _byTag[alias] = definition;
        }
    }

    public static ILanguageTable Shared => Loaded.Value;

    public IReadOnlyList<LanguageDefinition> All { get; }

    public LanguageDefinition? Find(string? tag) => tag is null ? null : _byTag.GetValueOrDefault(tag);

    public LanguageDefinition? For(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return Nearest(culture.Name);
    }

    public LanguageDefinition? Nearest(string? tag)
    {
        if (string.IsNullOrWhiteSpace(tag)) return null;
        var written = tag.Trim().Replace('_', '-');
        var script = written.Split('-').Skip(1).FirstOrDefault(IsScript);
        for (var shorter = written; shorter.Length > 0; shorter = Shorter(shorter))
        {
            if (Find(shorter) is { } found) return script is null || Writes(found, script) ? found : null;
        }
        return null;
    }

    private static bool IsScript(string subtag) => subtag.Length == 4 && subtag.All(char.IsAsciiLetter);

    private static bool Writes(LanguageDefinition definition, string script) => definition.Script.Equals(script, StringComparison.OrdinalIgnoreCase);

    private static string Shorter(string tag) => tag.LastIndexOf('-') is > 0 and var dash ? tag[..dash] : string.Empty;

    private static IPluralRule Rule(JsonElement conditions) =>
        new PluralRule(conditions.EnumerateObject().Select(condition => KeyValuePair.Create(condition.Name, condition.Value.GetString()!)).ToList());

    private static LanguageDefinition Read(JsonElement entry, Dictionary<string, Lazy<IPluralRule>> rules)
    {
        string Text(string name) => entry.GetProperty(name).GetString()!;
        return new LanguageDefinition(
            Text("tag"), Text("native"), Text("english"), Text("region"), Text("script"), Text("direction") == "rtl", rules[Text("plural")].Value,
            entry.TryGetProperty("aliases", out var aliases) ? [.. aliases.EnumerateArray().Select(alias => alias.GetString()!)] : [],
            entry.TryGetProperty("fallback", out var fallback) ? fallback.GetString() : null);
    }
}
