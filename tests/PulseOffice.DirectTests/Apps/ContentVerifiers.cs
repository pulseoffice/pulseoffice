using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using PulseOffice.DirectTests.Documents;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public interface IContentVerifier
{
    string Module { get; }

    bool Handles(string format);

    Task VerifyAsync(AgentReader agent, Expectations expect, AppRun run);
}

public abstract class ContentVerifier : IContentVerifier
{
    public abstract string Module { get; }

    protected abstract IReadOnlySet<string> Formats { get; }

    public bool Handles(string format) => Formats.Contains(format);

    public abstract Task VerifyAsync(AgentReader agent, Expectations expect, AppRun run);

    protected void NotReadable(AppRun run, string name, object? expected, string reason)
    {
        if (expected is null) return;
        if (expected is System.Collections.ICollection { Count: 0 }) return;
        run.Unverifiable(name, expected, reason, $"{Module}.{name.Replace(' ', '_')}.readable");
    }

    protected void CheckCharts(AppRun run, IReadOnlyList<ExpectedChart> expected, IReadOnlyList<JsonElement> actual)
    {
        var free = actual.ToList();
        foreach (var chart in expected)
        {
            var match = free.FirstOrDefault(found => SameType(chart.Type, found.GetProperty("chartType").GetString()) && (chart.Series is null || found.GetProperty("seriesCount").GetInt32() == chart.Series));
            var name = $"chart {chart.Type} ({chart.Series} series){(chart.Where is null ? "" : " on " + chart.Where)}";
            run.Check(name, match.ValueKind != JsonValueKind.Undefined, $"{chart.Type}, {chart.Series} series",
                actual.Count == 0 ? "no chart" : string.Join("; ", actual.Select(found => $"{found.GetProperty("chartType").GetString()}, {found.GetProperty("seriesCount").GetInt32()} series")), $"{Module}.charts.type", chart.Where);
            if (match.ValueKind != JsonValueKind.Undefined) free.Remove(match);
        }
    }

    private static bool SameType(string? expected, string? actual)
    {
        if (expected is null) return true;
        if (actual is null) return false;
        var wanted = expected.ToLowerInvariant() switch { "doughnut" => "donut", "col" => "column", var other => other };
        var found = actual.ToLowerInvariant().Replace("doughnut", "donut", StringComparison.Ordinal);
        return found.Contains(wanted, StringComparison.Ordinal);
    }

    protected static string Squeeze(string text) =>
        string.Join(' ', text.Split((char[])[' ', '\n', '\r', '\t', ' '], StringSplitOptions.RemoveEmptyEntries));
}

public sealed class FolioContentVerifier(IDetailVerifier details, IReaderProbeVerifier probes) : ContentVerifier
{
    private const string NoReader = "the agent API has no reader for it in Folio";

    public override string Module => "folio";

    protected override IReadOnlySet<string> Formats { get; } = new HashSet<string>(["odt", "docx", "fodt", "rtf", "doc"]);

    public override async Task VerifyAsync(AgentReader agent, Expectations expect, AppRun run)
    {
        var properties = await agent.JsonAsync("folio_doc_properties").ConfigureAwait(false);
        if (expect.Pages is { } pages)
        {
            var actual = await agent.PageCountAsync(Module).ConfigureAwait(false);
            run.Check("pages", actual == pages, pages, actual, "folio.pages.count");
        }
        List<string>? cells = null;
        List<string>? annotations = null;
        foreach (var text in expect.Texts ?? [])
        {
            var found = int.Parse(await agent.TextAsync("folio_doc_Find", new JsonObject { ["text"] = text, ["matchCase"] = true }).ConfigureAwait(false), CultureInfo.InvariantCulture);
            if (found > 0)
            {
                run.Check($"text \"{text}\"", true, "present", $"found {found} time(s) in the body", "folio.texts.find", text);
                continue;
            }
            cells ??= await CellTextsAsync(agent, properties.GetProperty("TableCount").GetInt32()).ConfigureAwait(false);
            var inCells = cells.Count(cell => cell.Contains(text, StringComparison.Ordinal));
            if (inCells > 0)
            {
                run.Check($"text \"{text}\"", true, "present", $"found in {inCells} table cell(s)", "folio.texts.find", text);
                continue;
            }
            annotations ??= await AnnotationTextsAsync(agent).ConfigureAwait(false);
            var inAnnotations = annotations.Any(annotation => Squeeze(annotation).Contains(Squeeze(text), StringComparison.Ordinal));
            run.Check($"text \"{text}\"", inAnnotations, "present", inAnnotations ? "found in a note, comment, text box, header or footer" : "not found in the body, table cells, notes, comments, text boxes, headers or footers", "folio.texts.find", text);
        }
        if (expect.Tables is { } tables) run.Check("tables", properties.GetProperty("TableCount").GetInt32() == tables, tables, properties.GetProperty("TableCount").GetInt32(), "folio.tables.count");
        if (expect.TrackedChanges is { } changes) run.Check("tracked changes", properties.GetProperty("ChangeCount").GetInt32() == changes, changes, properties.GetProperty("ChangeCount").GetInt32(), "folio.tracked_changes.count");
        if (expect.Scripts is { } scripts) run.Check("scripts", properties.GetProperty("MacroCount").GetInt32() == scripts, scripts, properties.GetProperty("MacroCount").GetInt32(), "folio.scripts.count");
        var objects = (await agent.JsonAsync("folio_doc_Objects").ConfigureAwait(false)).EnumerateArray().ToList();
        var families = objects.Select(item => item.TryGetProperty("content", out var content) ? content.GetProperty("type").GetString() : item.GetProperty("type").GetString()).ToList();
        if (expect.Shapes is { } shapes) run.Check("shapes", families.Count(family => family is "shape" or "group" or "textBox") == shapes, shapes, families.Count(family => family is "shape" or "group" or "textBox"), "folio.shapes.count");
        if (expect.Images is { } images) run.Check("images", families.Count(family => family == "image") == images, images, families.Count(family => family == "image"), "folio.images.count");
        if (expect.Charts is { Count: > 0 } charts)
            CheckCharts(run, charts, objects.Where(item => item.TryGetProperty("content", out var content) && content.GetProperty("type").GetString() == "chart").Select(item => item.GetProperty("content")).ToList());
        if (expect.Comments is { } comments)
        {
            var actual = (await agent.JsonAsync("folio_doc_Comments").ConfigureAwait(false)).EnumerateArray().Count(comment => comment.GetProperty("replyTo").ValueKind == JsonValueKind.Null);
            run.Check("comments", actual == comments, comments, actual, "folio.comments.count");
        }
        if (expect.Notes is { } notes)
        {
            var actual = (await agent.JsonAsync("folio_doc_Notes").ConfigureAwait(false)).GetProperty("notes").GetArrayLength();
            run.Check("notes", actual == notes, notes, actual, "folio.notes.count");
        }
        NotReadable(run, "sheets", expect.Sheets, "not a spreadsheet");
        NotReadable(run, "cells", expect.Cells, "not a spreadsheet");
        NotReadable(run, "named ranges", expect.NamedRanges, NoReader);
        NotReadable(run, "conditional formats", expect.ConditionalFormats, NoReader);
        NotReadable(run, "validations", expect.Validations, NoReader);
        if (expect.Details is { Count: > 0 } extra) await details.VerifyAsync(agent, extra, run).ConfigureAwait(false);
        if (expect.Probes is { Count: > 0 } detailed) await probes.VerifyAsync(agent, detailed, _ => Task.CompletedTask, run).ConfigureAwait(false);
    }

    private static async Task<List<string>> AnnotationTextsAsync(AgentReader agent)
    {
        var texts = new List<string>();
        texts.AddRange((await agent.JsonAsync("folio_doc_Notes").ConfigureAwait(false)).GetProperty("notes").EnumerateArray().Select(note => note.GetProperty("text").GetString() ?? ""));
        texts.AddRange((await agent.JsonAsync("folio_doc_Comments").ConfigureAwait(false)).EnumerateArray().Select(comment => comment.GetProperty("text").GetString() ?? ""));
        foreach (var style in (await agent.JsonAsync("folio_doc_PageStyles").ConfigureAwait(false)).EnumerateArray())
            foreach (var part in new[] { "header", "footer" })
                if (style.TryGetProperty(part, out var content))
                    foreach (var variant in content.EnumerateObject().Where(variant => variant.Value.ValueKind == JsonValueKind.String))
                        texts.Add(variant.Value.GetString()!);
        foreach (var item in (await agent.JsonAsync("folio_doc_Objects").ConfigureAwait(false)).EnumerateArray())
        {
            if (item.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String) texts.Add(text.GetString()!);
            if (item.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object && content.TryGetProperty("text", out var inner) && inner.ValueKind == JsonValueKind.String) texts.Add(inner.GetString()!);
        }
        return texts;
    }

    private static async Task<List<string>> CellTextsAsync(AgentReader agent, int tables)
    {
        const int MaximumRows = 200;
        const int MaximumColumns = 40;
        var texts = new List<string>();
        for (var table = 1; table <= tables; table++)
            for (var row = 1; row <= MaximumRows; row++)
            {
                var columns = 0;
                for (var column = 1; column <= MaximumColumns; column++)
                {
                    try
                    {
                        texts.Add(await agent.TextAsync("folio_doc_Cell", new JsonObject { ["table"] = table, ["row"] = row, ["column"] = column }).ConfigureAwait(false));
                        columns++;
                    }
                    catch (AgentToolException)
                    {
                        break;
                    }
                }
                if (columns == 0) break;
            }
        return texts;
    }
}

public sealed class DeckContentVerifier(IDetailVerifier details, IReaderProbeVerifier probes) : ContentVerifier
{
    public override string Module => "deck";

    protected override IReadOnlySet<string> Formats { get; } = new HashSet<string>(["odp", "pptx", "fodp", "ppt"]);

    public override async Task VerifyAsync(AgentReader agent, Expectations expect, AppRun run)
    {
        var properties = await agent.JsonAsync("deck_deck_properties").ConfigureAwait(false);
        var count = properties.GetProperty("SlideCount").GetInt32();
        var readable = new List<string>();
        var withNotes = 0;
        var families = new List<string?>();
        var tables = 0;
        var comments = 0;
        var transitions = 0;
        var animations = 0;
        var charts = new List<(int Slide, JsonElement Chart)>();
        for (var slide = 1; slide <= count; slide++)
        {
            var arguments = new JsonObject { ["slide"] = slide };
            var grouped = new HashSet<int>();
            foreach (var group in (await agent.JsonAsync("deck_deck_Groups", arguments.DeepClone().AsObject()).ConfigureAwait(false)).EnumerateArray())
            {
                foreach (var member in group.GetProperty("shapes").EnumerateArray()) grouped.Add(member.GetInt32());
                if (group.GetProperty("parent").ValueKind == JsonValueKind.Null) families.Add("group");
            }
            foreach (var shape in (await agent.JsonAsync("deck_deck_Shapes", arguments.DeepClone().AsObject()).ConfigureAwait(false)).EnumerateArray())
            {
                if (shape.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String) readable.Add(text.GetString()!);
                var family = shape.GetProperty("type").GetString();
                if (family == "text") continue;
                families.Add(grouped.Contains(shape.GetProperty("number").GetInt32()) && family is "shape" ? "grouped" : family);
                if (family == "table")
                {
                    tables++;
                    readable.AddRange(shape.GetProperty("content").GetProperty("cells").EnumerateArray().SelectMany(row => row.EnumerateArray()).Select(cell => cell.GetString() ?? ""));
                }
                if (family == "chart") charts.Add((slide, shape.GetProperty("content")));
            }
            var notes = await agent.TextAsync("deck_deck_Notes", arguments.DeepClone().AsObject()).ConfigureAwait(false);
            readable.Add(notes);
            if (Squeeze(notes).Length > 0) withNotes++;
            comments += (await agent.JsonAsync("deck_deck_Comments", arguments.DeepClone().AsObject()).ConfigureAwait(false)).GetArrayLength();
            if ((await agent.JsonAsync("deck_deck_Transition", arguments.DeepClone().AsObject()).ConfigureAwait(false)).GetProperty("kind").GetString() != "None") transitions++;
            animations += (await agent.JsonAsync("deck_deck_Animations", arguments.DeepClone().AsObject()).ConfigureAwait(false)).GetArrayLength();
        }
        var all = Squeeze(string.Join(' ', readable));
        if (expect.Slides is { } slides)
        {
            var blankStarter = slides == 0 && count == 1 && families.Count == 0 && all.Length == 0;
            run.Check(blankStarter ? "slides (an empty deck opens on one blank slide)" : "slides", count == slides || blankStarter, slides, count, "deck.slides.count");
        }
        foreach (var text in expect.Texts ?? [])
            run.Check($"text \"{text}\"", all.Contains(Squeeze(text), StringComparison.Ordinal), "present", all.Contains(Squeeze(text), StringComparison.Ordinal) ? "found in a shape, table or notes" : "not in any shape, table cell or notes", "deck.texts.find", text);
        if (expect.Notes is { } notesExpected) run.Check("slides with speaker notes", withNotes == notesExpected, notesExpected, withNotes, "deck.notes.count");
        if (expect.Scripts is { } scripts) run.Check("scripts", properties.GetProperty("MacroCount").GetInt32() == scripts, scripts, properties.GetProperty("MacroCount").GetInt32(), "deck.scripts.count");
        if (expect.Shapes is { } shapes) run.Check("shapes", families.Count(family => family is "shape" or "group") == shapes, shapes, families.Count(family => family is "shape" or "group"), "deck.shapes.count");
        if (expect.Images is { } images) run.Check("images", families.Count(family => family == "image") == images, images, families.Count(family => family == "image"), "deck.images.count");
        if (expect.Tables is { } tablesExpected) run.Check("tables", tables == tablesExpected, tablesExpected, tables, "deck.tables.count");
        if (expect.Comments is { } commentsExpected) run.Check("comments", comments == commentsExpected, commentsExpected, comments, "deck.comments.count");
        if (expect.Transitions is { } transitionsExpected) run.Check("slides with a transition", transitions == transitionsExpected, transitionsExpected, transitions, "deck.transitions.count");
        if (expect.Animations is { } animationsExpected) run.Check("animations", animations == animationsExpected, animationsExpected, animations, "deck.animations.count");
        if (expect.Charts is { Count: > 0 } chartsExpected)
            foreach (var chart in chartsExpected)
                CheckCharts(run, [chart], [.. charts.Where(found => chart.Where is null || found.Slide.ToString(CultureInfo.InvariantCulture) == chart.Where).Select(found => found.Chart)]);
        if (expect.Details is { Count: > 0 } extra) await details.VerifyAsync(agent, extra, run).ConfigureAwait(false);
        if (expect.Probes is { Count: > 0 } detailed) await probes.VerifyAsync(agent, detailed, _ => Task.CompletedTask, run).ConfigureAwait(false);
    }
}
