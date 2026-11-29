using System.Text.RegularExpressions;
using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public sealed class LedgerContentVerifier(IReaderProbeVerifier probes) : ContentVerifier
{
    public override string Module => "ledger";

    protected override IReadOnlySet<string> Formats { get; } = new HashSet<string>(["ods", "xlsx", "fods", "xls", "csv", "xlsm"]);

    public override async Task VerifyAsync(AgentReader agent, Expectations expect, AppRun run)
    {
        var properties = await agent.JsonAsync("ledger_doc_properties").ConfigureAwait(false);
        var sheets = properties.GetProperty("SheetNames").EnumerateArray().Select(name => name.GetString()!).ToList();
        if (expect.Sheets is { } expectedSheets) run.Check("sheets", expectedSheets.SequenceEqual(sheets), expectedSheets, sheets, "ledger.sheets.names");
        if (expect.Pages is { } pages)
        {
            var actual = await agent.PageCountAsync(Module).ConfigureAwait(false);
            run.Check("printed pages", actual == pages, pages, actual, "ledger.print.pages");
        }

        var rules = 0;
        var validations = 0;
        var objects = 0;
        var comments = 0;
        var shapes = 0;
        var images = 0;
        var charts = new List<(string Sheet, string Type, int? Series)>();
        var texts = (expect.Texts ?? []).Distinct(StringComparer.Ordinal).ToDictionary(text => text, _ => (string?)null);
        foreach (var sheet in sheets)
        {
            await Activate(agent, sheet).ConfigureAwait(false);
            rules += (await agent.JsonAsync("ledger_rules_properties").ConfigureAwait(false)).GetProperty("Count").GetInt32();
            validations += (await agent.JsonAsync("ledger_validation_properties").ConfigureAwait(false)).GetProperty("Count").GetInt32();
            objects += (await agent.JsonAsync("ledger_sheet_properties").ConfigureAwait(false)).GetProperty("ObjectCount").GetInt32();
            comments += (await agent.JsonAsync("ledger_comments_properties").ConfigureAwait(false)).GetProperty("Count").GetInt32();
            foreach (var item in (await agent.JsonAsync("ledger_objects_List").ConfigureAwait(false)).EnumerateArray())
            {
                var kind = item.TryGetProperty("Kind", out var value) ? value.GetString() ?? "" : "";
                if (item.TryGetProperty("ChartType", out var type))
                    charts.Add((sheet, type.GetString() ?? "", item.TryGetProperty("SeriesCount", out var series) && series.ValueKind == JsonValueKind.Number ? series.GetInt32() : null));
                else if (kind.Contains("Image", StringComparison.OrdinalIgnoreCase) || kind.Contains("Picture", StringComparison.OrdinalIgnoreCase)) images++;
                else if (kind.Contains("Shape", StringComparison.OrdinalIgnoreCase)) shapes++;
            }
            foreach (var text in texts.Keys.Where(text => texts[text] is null).ToList())
            {
                var found = await agent.JsonAsync("ledger_sheet_Find", new JsonObject { ["text"] = text, ["inFormulas"] = false, ["matchCase"] = true }).ConfigureAwait(false);
                if (found.GetArrayLength() > 0) texts[text] = sheet + "!" + found[0].GetString();
            }
            foreach (var cell in (expect.Cells ?? []).Where(cell => (cell.Sheet ?? sheets[0]) == sheet))
                await CellAsync(agent, sheet, cell, run).ConfigureAwait(false);
        }
        foreach (var cell in (expect.Cells ?? []).Where(cell => !sheets.Contains(cell.Sheet ?? sheets.FirstOrDefault() ?? "")))
            run.Check($"cell {cell.Sheet}.{cell.Ref}", false, Show(cell.Value), "sheet missing", "ledger.cells.value", $"{cell.Sheet}!{cell.Ref}");
        foreach (var (text, where) in texts)
            run.Check($"text \"{text}\"", where is not null, "present", where is not null ? "found" : "not found in any sheet", "ledger.texts.find", where);

        if (expect.ConditionalFormats is { } expectedRules) run.Check("conditional formats", rules == expectedRules, expectedRules, rules, "ledger.conditional.count");
        if (expect.Validations is { } expectedValidations) run.Check("validations", validations == expectedValidations, expectedValidations, validations, "ledger.validation.count");
        if (expect.NamedRanges is { Count: > 0 } names)
        {
            var actual = properties.GetProperty("Names").EnumerateArray().Select(name => name.GetString()!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            var missing = names.Where(name => !actual.Contains(name)).ToList();
            run.Check("named ranges", missing.Count == 0, names, missing.Count == 0 ? string.Join(", ", actual) : "missing: " + string.Join(", ", missing), "ledger.names.list");
        }
        if (expect.Scripts is { } scripts) run.Check("scripts", properties.GetProperty("MacroCount").GetInt32() == scripts, scripts, properties.GetProperty("MacroCount").GetInt32(), "ledger.scripts.count");

        var placed = (expect.Charts?.Count ?? 0) + (expect.Shapes ?? 0) + (expect.Images ?? 0);
        if (placed > 0) run.Check("placed objects (charts + shapes + images) at least", objects >= placed, placed, objects, "ledger.objects.count");
        foreach (var chart in expect.Charts ?? [])
        {
            var name = $"chart {chart.Type} on {chart.Where}";
            var match = charts.FirstOrDefault(found => (chart.Where is null || found.Sheet == chart.Where) && ChartTypeMatches(chart.Type, found.Type));
            if (match.Type is null)
            {
                var there = charts.Where(found => chart.Where is null || found.Sheet == chart.Where).Select(found => found.Type).ToList();
                run.Check(name, false, chart.Type, there.Count == 0 ? "no chart on the sheet" : string.Join(", ", there), "ledger.charts.type", chart.Where);
                continue;
            }
            charts.Remove(match);
            if (chart.Series is { } series) run.Check(name + " series", match.Series == series, series, match.Series?.ToString(CultureInfo.InvariantCulture) ?? "unreadable", "ledger.charts.series", chart.Where);
            else run.Check(name, true, chart.Type, match.Type, "ledger.charts.type", chart.Where);
        }
        if (expect.Shapes is { } expectedShapes) run.Check("shapes", shapes == expectedShapes, expectedShapes, shapes, "ledger.shapes.count");
        if (expect.Images is { } expectedImages) run.Check("images", images == expectedImages, expectedImages, images, "ledger.images.count");
        if (expect.Comments is { } expectedComments) run.Check("comments", comments == expectedComments, expectedComments, comments, "ledger.comments.count");
        if (expect.Tables is { } expectedTables)
        {
            var tables = (await agent.JsonAsync("ledger_book_Tables").ConfigureAwait(false)).GetArrayLength();
            run.Check("tables", tables == expectedTables, expectedTables, tables, "ledger.tables.count");
        }
        if (expect.Ledger?.Probes is { Count: > 0 } detailed)
            await probes.VerifyAsync(agent, detailed, sheet => Activate(agent, sheet), run).ConfigureAwait(false);
        if (sheets.Count > 0) await Activate(agent, sheets[0]).ConfigureAwait(false);
    }

    private static async Task Activate(AgentReader agent, string sheet) =>
        await agent.TextAsync("ledger_doc_Activate", new JsonObject { ["name"] = sheet }).ConfigureAwait(false);

    private static async Task CellAsync(AgentReader agent, string sheet, ExpectedCell cell, AppRun run)
    {
        var name = $"cell {sheet}.{cell.Ref}";
        var location = $"{sheet}!{cell.Ref}";
        if (cell.Formula is { } formula)
        {
            var actual = await agent.TextAsync("ledger_sheet_Formula", new JsonObject { ["reference"] = cell.Ref }).ConfigureAwait(false);
            run.Check(name + " formula", Formula(actual) == Formula(formula), formula, actual, "ledger.cells.formula", location);
        }
        if (cell.Value.ValueKind == JsonValueKind.Number)
        {
            var expected = cell.Value.GetDouble();
            var text = await agent.TextAsync("ledger_sheet_Number", new JsonObject { ["reference"] = cell.Ref }).ConfigureAwait(false);
            var parsed = double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var actual);
            var tolerance = cell.Tolerance ?? 1e-9 * Math.Max(1, Math.Abs(expected));
            var shown = parsed ? actual.ToString("R", CultureInfo.InvariantCulture) : text;
            if (!parsed || Math.Abs(actual - expected) > tolerance)
                shown += " (displayed " + await agent.TextAsync("ledger_sheet_Read", new JsonObject { ["reference"] = cell.Ref }).ConfigureAwait(false) + ")";
            run.Check(name + " value", parsed && Math.Abs(actual - expected) <= tolerance, expected, shown, "ledger.cells.value", location);
        }
        else if (cell.Value.ValueKind is JsonValueKind.String or JsonValueKind.True or JsonValueKind.False)
        {
            var expected = Show(cell.Value);
            var actual = await agent.TextAsync("ledger_sheet_Read", new JsonObject { ["reference"] = cell.Ref }).ConfigureAwait(false);
            run.Check(name + " value", string.Equals(actual, expected, cell.Value.ValueKind == JsonValueKind.String ? StringComparison.Ordinal : StringComparison.OrdinalIgnoreCase), expected, actual, "ledger.cells.value", location);
        }
    }

    private static bool ChartTypeMatches(string? expected, string actual) => expected?.ToLowerInvariant() switch
    {
        null or "" => true,
        "combo" => actual.Contains("Line", StringComparison.OrdinalIgnoreCase) && actual.Contains("Column", StringComparison.OrdinalIgnoreCase),
        "stock" => actual.StartsWith("Stock", StringComparison.OrdinalIgnoreCase) || actual.Equals("Candlestick", StringComparison.OrdinalIgnoreCase),
        "column" => actual.Contains("Column", StringComparison.OrdinalIgnoreCase) && !actual.Contains("Line", StringComparison.OrdinalIgnoreCase),
        "line" => actual.Contains("Line", StringComparison.OrdinalIgnoreCase) && !actual.Contains("Column", StringComparison.OrdinalIgnoreCase) && !actual.StartsWith("Scatter", StringComparison.OrdinalIgnoreCase),
        "pie" => actual.Contains("Pie", StringComparison.OrdinalIgnoreCase),
        var kind => actual.Contains(kind, StringComparison.OrdinalIgnoreCase),
    };

    private static string Formula(string formula) =>
        new string(Regex.Replace(formula.TrimStart('='), @"'([\p{L}\p{N}_]+)'(?=[!.])", "$1").Where(character => !char.IsWhiteSpace(character) && character != '$').Select(character => character switch { ';' => ',', '!' => '.', _ => character }).ToArray()).ToUpperInvariant();

    private static string Show(JsonElement value) => value.ValueKind switch
    {
        JsonValueKind.String => value.GetString()!,
        JsonValueKind.True => "TRUE",
        JsonValueKind.False => "FALSE",
        _ => value.GetRawText(),
    };
}
