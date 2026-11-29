using System.Globalization;
using System.Text.Json;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public interface IDetailVerifier
{
    Task VerifyAsync(AgentReader agent, IReadOnlyDictionary<string, JsonElement> details, AppRun run);
}

public abstract class DetailVerifier : IDetailVerifier
{
    protected const double PointTolerance = 0.6;
    protected const double CentimetreTolerance = 0.05;

    protected abstract string Module { get; }

    public abstract Task VerifyAsync(AgentReader agent, IReadOnlyDictionary<string, JsonElement> details, AppRun run);

    protected string Id(string field, string aspect) => $"{Module}.{field}.{aspect}";

    protected IReadOnlyList<JsonElement> Items(IReadOnlyDictionary<string, JsonElement> details, string key) =>
        details.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.Array ? [.. value.EnumerateArray()] : [];

    protected JsonElement? Item(IReadOnlyDictionary<string, JsonElement> details, string key) =>
        details.TryGetValue(key, out var value) && value.ValueKind == JsonValueKind.Object ? value : null;

    protected string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null
            ? value.ValueKind == JsonValueKind.String ? value.GetString() : value.GetRawText()
            : null;

    protected double? Number(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.Number ? value.GetDouble() : null;

    protected bool Flag(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind == JsonValueKind.True;

    protected bool Has(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value) && value.ValueKind != JsonValueKind.Null;

    protected string Squeeze(string? text) =>
        string.Join(' ', (text ?? "").Split((char[])[' ', '\n', '\r', '\t', ' '], StringSplitOptions.RemoveEmptyEntries));

    protected bool Contains(string? haystack, string? needle) =>
        needle is null || Squeeze(haystack).Contains(Squeeze(needle), StringComparison.Ordinal);

    protected string StyleKey(string? name) => (name ?? "").Replace("_20_", " ", StringComparison.Ordinal).Trim().ToLowerInvariant();

    protected string Show(double value) => value.ToString("0.###", CultureInfo.InvariantCulture);

    protected void Field(List<string> mismatches, string name, bool same, object? expected, object? actual)
    {
        if (!same) mismatches.Add($"{name} {Format(expected)} != {Format(actual)}");
    }

    protected void NumberField(List<string> mismatches, JsonElement expected, string expectedName, JsonElement actual, string actualName, double tolerance, double? absent = null)
    {
        if (Number(expected, expectedName) is not { } wanted) return;
        var found = Number(actual, actualName) ?? absent;
        Field(mismatches, actualName, found is { } value && Math.Abs(value - wanted) <= tolerance, wanted, found);
    }

    protected void BoolField(List<string> mismatches, JsonElement expected, string expectedName, JsonElement actual, string actualName)
    {
        if (!Has(expected, expectedName)) return;
        Field(mismatches, actualName, Flag(expected, expectedName) == Flag(actual, actualName), Flag(expected, expectedName), Flag(actual, actualName));
    }

    protected void TextField(List<string> mismatches, JsonElement expected, string expectedName, JsonElement actual, string actualName)
    {
        if (Text(expected, expectedName) is not { } wanted) return;
        var found = Text(actual, actualName);
        Field(mismatches, actualName, string.Equals(wanted, found, StringComparison.OrdinalIgnoreCase), wanted, found);
    }

    protected void ColorField(List<string> mismatches, JsonElement expected, string expectedName, JsonElement actual, string actualName)
    {
        if (Text(expected, expectedName) is not { } wanted) return;
        var found = Text(actual, actualName)?.TrimStart('#');
        Field(mismatches, actualName, string.Equals(wanted.TrimStart('#'), found, StringComparison.OrdinalIgnoreCase), "#" + wanted.TrimStart('#'), found is null ? null : "#" + found);
    }

    protected List<string> RunMismatches(JsonElement expected, JsonElement run)
    {
        var mismatches = new List<string>();
        foreach (var (wanted, actual) in new[] { ("bold", "bold"), ("italic", "italic"), ("underline", "underline"), ("strike", "strikethrough"), ("hidden", "hidden") })
            BoolField(mismatches, expected, wanted, run, actual);
        NumberField(mismatches, expected, "size", run, "fontSize", PointTolerance);
        TextField(mismatches, expected, "font", run, "font");
        TextField(mismatches, expected, "baseline", run, "baseline");
        ColorField(mismatches, expected, "color", run, "color");
        ColorField(mismatches, expected, "highlight", run, "highlight");
        if (Text(expected, "language") is { } language)
        {
            var found = Text(run, "language")?.Replace('_', '-');
            Field(mismatches, "language", found is not null && (found.StartsWith(language, StringComparison.OrdinalIgnoreCase) || language.StartsWith(found, StringComparison.OrdinalIgnoreCase)), language, found);
        }
        return mismatches;
    }

    protected void CheckRuns(AppRun run, IReadOnlyList<JsonElement> expected, IReadOnlyList<(string Where, JsonElement Run)> runs, Func<JsonElement, string?>? unreadable = null)
    {
        foreach (var wanted in expected)
        {
            var text = Text(wanted, "text") ?? "";
            var name = $"run \"{text}\" formatting";
            var candidates = runs.Where(found => Contains(Text(found.Run, "text"), text)).ToList();
            if (candidates.Count == 0)
            {
                if (unreadable?.Invoke(wanted) is { } reason) run.Unverifiable(name, Describe(wanted), reason, Id("runs", "formatting"), null);
                else run.Check(name, false, Describe(wanted), "no run contains the text", Id("runs", "formatting"));
                continue;
            }
            var results = candidates.Select(found => (found.Where, Mismatches: RunMismatches(wanted, found.Run))).ToList();
            var best = results.OrderBy(result => result.Mismatches.Count).First();
            run.Check(name, best.Mismatches.Count == 0, Describe(wanted), best.Mismatches.Count == 0 ? "matches in " + best.Where : string.Join("; ", best.Mismatches) + " in " + best.Where, Id("runs", "formatting"), best.Where);
        }
    }

    protected string Describe(JsonElement element) =>
        element.ValueKind == JsonValueKind.Object
            ? string.Join(", ", element.EnumerateObject().Where(property => property.Name != "text").Select(property => $"{property.Name}={(property.Value.ValueKind == JsonValueKind.String ? property.Value.GetString() : property.Value.GetRawText())}"))
            : element.GetRawText();

    private string Format(object? value) => value switch
    {
        null => "none",
        double number => Show(number),
        bool flag => flag ? "true" : "false",
        _ => value.ToString() ?? "",
    };
}
