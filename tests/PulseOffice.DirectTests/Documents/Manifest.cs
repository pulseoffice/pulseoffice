using System.Text.Json;
using System.Text.Json.Serialization;

namespace PulseOffice.DirectTests.Documents;

public sealed record DocumentManifest(
    [property: JsonPropertyName("file")] string File,
    [property: JsonPropertyName("group")] string Group,
    [property: JsonPropertyName("category")] string Category,
    [property: JsonPropertyName("format")] string Format,
    [property: JsonPropertyName("producer")] string? Producer,
    [property: JsonPropertyName("seed")] JsonElement? Seed,
    [property: JsonPropertyName("expect")] Expectations Expect,
    [property: JsonPropertyName("notes")] string? Notes)
{
    public string Id => File.Replace('\\', '/');
}

public sealed record Expectations(
    [property: JsonPropertyName("pages")] int? Pages,
    [property: JsonPropertyName("sheets")] IReadOnlyList<string>? Sheets,
    [property: JsonPropertyName("slides")] int? Slides,
    [property: JsonPropertyName("texts")] IReadOnlyList<string>? Texts,
    [property: JsonPropertyName("cells")] IReadOnlyList<ExpectedCell>? Cells,
    [property: JsonPropertyName("charts")] IReadOnlyList<ExpectedChart>? Charts,
    [property: JsonPropertyName("shapes")] int? Shapes,
    [property: JsonPropertyName("images")] int? Images,
    [property: JsonPropertyName("tables")] int? Tables,
    [property: JsonPropertyName("comments")] int? Comments,
    [property: JsonPropertyName("notes")] int? Notes,
    [property: JsonPropertyName("tracked_changes")] int? TrackedChanges,
    [property: JsonPropertyName("conditional_formats")] int? ConditionalFormats,
    [property: JsonPropertyName("validations")] int? Validations,
    [property: JsonPropertyName("named_ranges")] IReadOnlyList<string>? NamedRanges,
    [property: JsonPropertyName("transitions")] int? Transitions,
    [property: JsonPropertyName("animations")] int? Animations,
    [property: JsonPropertyName("scripts")] int? Scripts,
    [property: JsonPropertyName("ledger")] LedgerExpectations? Ledger = null,
    [property: JsonPropertyName("probes")] IReadOnlyList<ReaderProbe>? Probes = null)
{
    [JsonExtensionData]
    public Dictionary<string, JsonElement>? Details { get; init; }
}

public sealed record ExpectedCell(
    [property: JsonPropertyName("sheet")] string? Sheet,
    [property: JsonPropertyName("ref")] string Ref,
    [property: JsonPropertyName("formula")] string? Formula,
    [property: JsonPropertyName("value")] JsonElement Value,
    [property: JsonPropertyName("tolerance")] double? Tolerance);

public sealed record ExpectedChart(
    [property: JsonPropertyName("where")] string? Where,
    [property: JsonPropertyName("type")] string? Type,
    [property: JsonPropertyName("series")] int? Series);
