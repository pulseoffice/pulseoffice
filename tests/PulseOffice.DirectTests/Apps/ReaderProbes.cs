using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public interface IJsonPathReader
{
    IReadOnlyList<JsonElement> Select(JsonElement root, string path);
}

public sealed class JsonPathReader : IJsonPathReader
{
    public IReadOnlyList<JsonElement> Select(JsonElement root, string path)
    {
        IEnumerable<JsonElement> current = [root];
        foreach (var segment in Segments(path))
            current = current.SelectMany(node => Step(node, segment)).ToList();
        return current.Where(node => node.ValueKind != JsonValueKind.Undefined).ToList();
    }

    private static IEnumerable<string> Segments(string path)
    {
        var parts = new List<string>();
        var depth = 0;
        var start = 0;
        for (var index = 0; index < path.Length; index++)
        {
            if (path[index] == '[') depth++;
            else if (path[index] == ']') depth--;
            else if (path[index] == '.' && depth == 0)
            {
                parts.Add(path[start..index]);
                start = index + 1;
            }
        }
        parts.Add(path[start..]);
        return parts.Where(part => part.Length > 0);
    }

    private static IEnumerable<JsonElement> Step(JsonElement node, string segment)
    {
        if (segment == "#")
        {
            var count = node.ValueKind switch
            {
                JsonValueKind.Array => node.GetArrayLength(),
                JsonValueKind.Object => node.EnumerateObject().Count(),
                JsonValueKind.Null => 0,
                _ => -1,
            };
            if (count >= 0) yield return JsonSerializer.SerializeToElement(count);
            yield break;
        }
        if (segment == "*")
        {
            if (node.ValueKind == JsonValueKind.Array)
                foreach (var item in node.EnumerateArray()) yield return item;
            else if (node.ValueKind == JsonValueKind.Object)
                foreach (var property in node.EnumerateObject()) yield return property.Value;
            yield break;
        }
        if (segment.StartsWith('[') && segment.EndsWith(']') && segment.Contains('='))
        {
            var filter = segment[1..^1];
            var key = filter[..filter.IndexOf('=')];
            var wanted = filter[(filter.IndexOf('=') + 1)..];
            if (node.ValueKind != JsonValueKind.Array) yield break;
            foreach (var item in node.EnumerateArray())
                if (item.ValueKind == JsonValueKind.Object && Property(item, key) is { } value && string.Equals(Text(value), wanted, StringComparison.OrdinalIgnoreCase))
                    yield return item;
            yield break;
        }
        if (int.TryParse(segment, NumberStyles.Integer, CultureInfo.InvariantCulture, out var position))
        {
            if (node.ValueKind == JsonValueKind.Array && position >= 0 && position < node.GetArrayLength()) yield return node[position];
            yield break;
        }
        if (node.ValueKind == JsonValueKind.Object && Property(node, segment) is { } found) yield return found;
    }

    private static JsonElement? Property(JsonElement node, string name)
    {
        foreach (var property in node.EnumerateObject())
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase)) return property.Value;
        return null;
    }

    public static string Text(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString() ?? "",
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Null => "null",
        _ => value.GetRawText(),
    };
}

public interface IReaderProbeVerifier
{
    Task VerifyAsync(AgentReader agent, IReadOnlyList<ReaderProbe> probes, Func<string, Task> activate, AppRun run);
}

public sealed class ReaderProbeVerifier(IJsonPathReader paths) : IReaderProbeVerifier
{
    public async Task VerifyAsync(AgentReader agent, IReadOnlyList<ReaderProbe> probes, Func<string, Task> activate, AppRun run)
    {
        var cache = new Dictionary<string, JsonElement?>(StringComparer.Ordinal);
        string? active = null;
        foreach (var probe in probes.OrderBy(probe => probe.Sheet ?? "", StringComparer.Ordinal))
        {
            if (probe.Sheet is { } sheet && sheet != active)
            {
                try
                {
                    await activate(sheet).ConfigureAwait(false);
                }
                catch (AgentToolException exception)
                {
                    run.Check(Name(probe), false, Shown(probe.Expected), "sheet could not be activated: " + exception.Message, probe.Id, probe.Location);
                    continue;
                }
                active = sheet;
            }
            var key = $"{active}|{probe.Tool}|{probe.Arguments?.GetRawText()}";
            if (!cache.TryGetValue(key, out var reply))
            {
                reply = await CallAsync(agent, probe, run).ConfigureAwait(false);
                cache[key] = reply;
            }
            if (reply is not { } root) continue;
            Judge(probe, root, run);
        }
    }

    private async Task<JsonElement?> CallAsync(AgentReader agent, ReaderProbe probe, AppRun run)
    {
        var arguments = probe.Arguments is { ValueKind: JsonValueKind.Object } given
            ? JsonNode.Parse(given.GetRawText())!.AsObject()
            : [];
        try
        {
            var text = await agent.TextAsync(probe.Tool, arguments).ConfigureAwait(false);
            try
            {
                using var document = JsonDocument.Parse(text);
                return document.RootElement.Clone();
            }
            catch (JsonException)
            {
                return JsonSerializer.SerializeToElement(text);
            }
        }
        catch (Exception exception) when (exception is not OperationCanceledException)
        {
            if (exception.Message.Contains("Unknown tool", StringComparison.OrdinalIgnoreCase))
                run.Unverifiable(Name(probe), Shown(probe.Expected), $"the agent has no tool {probe.Tool}", probe.Id, probe.Location);
            else
                run.Check(Name(probe), false, Shown(probe.Expected), $"{probe.Tool} failed: {exception.Message}", probe.Id, probe.Location);
            return null;
        }
    }

    private void Judge(ReaderProbe probe, JsonElement root, AppRun run)
    {
        var found = paths.Select(root, probe.Path);
        var compare = probe.Compare ?? "equals";
        if (found.Count == 0)
        {
            if (compare == "absent")
            {
                run.Check(Name(probe), true, "absent", "absent", probe.Id, probe.Location);
                return;
            }
            run.Unverifiable(Name(probe), Shown(probe.Expected), $"{probe.Tool} gives no {probe.Path}", probe.Id, probe.Location);
            return;
        }
        var passed = found.Any(value => Matches(compare, probe.Expected, value, probe.Tolerance));
        var actual = string.Join(" | ", found.Take(6).Select(JsonPathReader.Text));
        run.Check(Name(probe), passed, Shown(probe.Expected), actual.Length > 400 ? actual[..400] + "…" : actual, probe.Id, probe.Location);
    }

    private static bool Matches(string compare, JsonElement expected, JsonElement actual, double? tolerance)
    {
        var wanted = JsonPathReader.Text(expected);
        var got = JsonPathReader.Text(actual);
        switch (compare)
        {
            case "exists":
                return actual.ValueKind is not (JsonValueKind.Null or JsonValueKind.Undefined);
            case "absent":
                return actual.ValueKind is JsonValueKind.Null;
            case "contains":
                return got.Contains(wanted, StringComparison.Ordinal);
            case "icontains":
                return got.Contains(wanted, StringComparison.OrdinalIgnoreCase);
            case "iequals":
                return string.Equals(got.TrimStart('#'), wanted.TrimStart('#'), StringComparison.OrdinalIgnoreCase);
            case "differs":
                return !string.Equals(got, wanted, StringComparison.OrdinalIgnoreCase);
            case "atleast":
                return Number(actual) is { } low && Number(expected) is { } floor && low >= floor;
        }
        if (expected.ValueKind is JsonValueKind.Array or JsonValueKind.Object)
            return Structured(actual) is { } structure && JsonNode.DeepEquals(JsonNode.Parse(expected.GetRawText()), structure);
        if (expected.ValueKind == JsonValueKind.Number)
            return Number(actual) is { } number && Math.Abs(number - expected.GetDouble()) <= (tolerance ?? 1e-9 * Math.Max(1, Math.Abs(expected.GetDouble())));
        if (expected.ValueKind is JsonValueKind.True or JsonValueKind.False)
            return string.Equals(got, wanted, StringComparison.OrdinalIgnoreCase);
        return string.Equals(got, wanted, StringComparison.Ordinal);
    }

    private static JsonNode? Structured(JsonElement value)
    {
        if (value.ValueKind is JsonValueKind.Array or JsonValueKind.Object) return JsonNode.Parse(value.GetRawText());
        if (value.ValueKind != JsonValueKind.String) return null;
        try
        {
            return JsonNode.Parse(value.GetString() ?? "");
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static double? Number(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.Number => value.GetDouble(),
        JsonValueKind.String when double.TryParse(value.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) => parsed,
        _ => null,
    };

    private static string Name(ReaderProbe probe) =>
        $"{probe.What ?? probe.Id}{(probe.Location is null ? "" : " at " + probe.Location)}";

    private static string Shown(JsonElement expected) => JsonPathReader.Text(expected);
}
