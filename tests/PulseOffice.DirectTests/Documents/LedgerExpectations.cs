using System.Text.Json;
using System.Text.Json.Serialization;

namespace PulseOffice.DirectTests.Documents;

public sealed record LedgerExpectations(
    [property: JsonPropertyName("probes")] IReadOnlyList<ReaderProbe>? Probes,
    [property: JsonPropertyName("functions")] IReadOnlyList<string>? Functions);

public sealed record ReaderProbe(
    [property: JsonPropertyName("id")] string Id,
    [property: JsonPropertyName("sheet")] string? Sheet,
    [property: JsonPropertyName("tool")] string Tool,
    [property: JsonPropertyName("args")] JsonElement? Arguments,
    [property: JsonPropertyName("path")] string Path,
    [property: JsonPropertyName("expected")] JsonElement Expected,
    [property: JsonPropertyName("compare")] string? Compare,
    [property: JsonPropertyName("tolerance")] double? Tolerance,
    [property: JsonPropertyName("location")] string? Location,
    [property: JsonPropertyName("what")] string? What);
