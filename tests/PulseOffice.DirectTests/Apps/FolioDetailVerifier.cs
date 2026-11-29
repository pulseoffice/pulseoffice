using System.Text.Json;
using System.Text.Json.Nodes;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public sealed class FolioDetailVerifier : DetailVerifier
{
    private const double LineSpacingTolerance = 0.02;
    private const double DegreeTolerance = 1;

    private const int MaximumParagraphs = 800;

    protected override string Module => "folio";

    public override async Task VerifyAsync(AgentReader agent, IReadOnlyDictionary<string, JsonElement> details, AppRun run)
    {
        await ParagraphsAsync(agent, details, run).ConfigureAwait(false);
        await TablesAsync(agent, Items(details, "table_details"), run).ConfigureAwait(false);
        await ObjectsAsync(agent, Items(details, "object_details"), run).ConfigureAwait(false);
        await CommentsAsync(agent, Items(details, "comment_details"), run).ConfigureAwait(false);
        await NotesAsync(agent, Items(details, "note_details"), run).ConfigureAwait(false);
        await ChangesAsync(agent, Items(details, "change_details"), run).ConfigureAwait(false);
        await FieldsAsync(agent, Items(details, "fields"), run).ConfigureAwait(false);
        await HyperlinksAsync(agent, Items(details, "hyperlinks"), run).ConfigureAwait(false);
        await BookmarksAsync(agent, Items(details, "bookmarks"), run).ConfigureAwait(false);
        await ControlsAsync(agent, Items(details, "content_controls"), run).ConfigureAwait(false);
        await SectionsAsync(agent, Items(details, "text_sections"), run).ConfigureAwait(false);
        if (Item(details, "page_setup") is { } page) await PageSetupAsync(agent, page, run).ConfigureAwait(false);
        await StylesAsync(agent, Items(details, "styles"), run).ConfigureAwait(false);
        if (Item(details, "properties") is { } properties) await PropertiesAsync(agent, properties, run).ConfigureAwait(false);
        foreach (var key in details.Keys.Where(key => key is "slide_details" or "shape_details" or "transition_details" or "animation_details" or "slide_sections" or "show"))
            run.Unverifiable(key, details[key].GetRawText(), "not a presentation", $"folio.{key}.module");
    }

    private async Task ParagraphsAsync(AgentReader agent, IReadOnlyDictionary<string, JsonElement> details, AppRun run)
    {
        var paragraphs = Items(details, "paragraphs");
        var runs = Items(details, "runs");
        if (paragraphs.Count == 0 && runs.Count == 0) return;
        var count = (await agent.JsonAsync("folio_doc_properties").ConfigureAwait(false)).GetProperty("ParagraphCount").GetInt32();
        var read = new List<JsonElement>();
        for (var number = 1; number <= Math.Min(count, MaximumParagraphs); number++)
            read.Add(await agent.JsonAsync("folio_doc_ParagraphInfo", new JsonObject { ["paragraph"] = number }).ConfigureAwait(false));
        var complete = count <= MaximumParagraphs;
        foreach (var wanted in paragraphs)
        {
            var text = Text(wanted, "text") ?? "";
            var name = $"paragraph \"{text}\"";
            var candidates = read.Where(paragraph => Squeeze(Text(paragraph, "text")) == Squeeze(text)).ToList();
            if (candidates.Count == 0) candidates = read.Where(paragraph => Contains(Text(paragraph, "text"), text)).ToList();
            if (candidates.Count == 0)
            {
                if (complete) run.Check(name, false, Describe(wanted), "no paragraph contains the text", Id("paragraphs", "formatting"));
                else run.Unverifiable(name, Describe(wanted), $"only the first {MaximumParagraphs} of {count} paragraphs are read", Id("paragraphs", "formatting"));
                continue;
            }
            var (found, mismatches) = candidates.Select(paragraph => (paragraph, ParagraphMismatches(wanted, paragraph))).OrderBy(pair => pair.Item2.Count).First();
            run.Check(name, mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? "matches paragraph " + Text(found, "number") : string.Join("; ", mismatches), Id("paragraphs", "formatting"), "paragraph " + Text(found, "number"));
        }
        var all = read.SelectMany(paragraph => paragraph.TryGetProperty("runs", out var items) ? items.EnumerateArray().Select(item => ("paragraph " + Text(paragraph, "number"), item)) : []).ToList();
        CheckRuns(run, runs, all, complete ? null : _ => $"only the first {MaximumParagraphs} of {count} paragraphs are read");
    }

    private List<string> ParagraphMismatches(JsonElement wanted, JsonElement found)
    {
        var mismatches = new List<string>();
        if (Number(wanted, "outline_level") is { } level && !StyleKey(Text(found, "style")).Replace(" ", "", StringComparison.Ordinal).EndsWith("heading" + level, StringComparison.Ordinal))
            NumberField(mismatches, wanted, "outline_level", found, "outlineLevel", 0);
        NumberField(mismatches, wanted, "list_level", found, "listLevel", 0);
        NumberField(mismatches, wanted, "space_before_pt", found, "spaceBeforePt", PointTolerance, 0);
        NumberField(mismatches, wanted, "space_after_pt", found, "spaceAfterPt", PointTolerance, 0);
        NumberField(mismatches, wanted, "margin_start_pt", found, "marginStartPt", PointTolerance, 0);
        NumberField(mismatches, wanted, "indent_pt", found, "indentPt", PointTolerance, 0);
        NumberField(mismatches, wanted, "line_spacing", found, "lineSpacing", LineSpacingTolerance);
        TextField(mismatches, wanted, "align", found, "align");
        TextField(mismatches, wanted, "direction", found, "direction");
        BoolField(mismatches, wanted, "keep_with_next", found, "keepWithNext");
        BoolField(mismatches, wanted, "page_break_before", found, "pageBreakBefore");
        if (Text(wanted, "list") is { } list)
        {
            var bullet = Flag(found, "bullet");
            var numbered = Flag(found, "numbered");
            Field(mismatches, "list", list == "numbered" ? numbered : bullet && !numbered, list, numbered ? "numbered" : bullet ? "bullet" : "none");
        }
        if (Text(wanted, "style") is { } style)
            Field(mismatches, "style", StyleKey(style) == StyleKey(Text(found, "style")), style, Text(found, "style"));
        return mismatches;
    }

    private async Task TablesAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var count = (await agent.JsonAsync("folio_doc_properties").ConfigureAwait(false)).GetProperty("TableCount").GetInt32();
        var tables = new List<JsonElement>();
        for (var number = 1; number <= count; number++)
            tables.Add(await agent.JsonAsync("folio_doc_TableInfo", new JsonObject { ["table"] = number }).ConfigureAwait(false));
        foreach (var wanted in expected)
        {
            var marker = Text(wanted, "marker") ?? "";
            var name = $"table \"{marker}\"";
            var found = tables.FirstOrDefault(table => Cell(table, 1, 1) is { } cell && Contains(Text(cell, "text"), marker));
            if (found.ValueKind == JsonValueKind.Undefined)
            {
                run.Check(name, false, Describe(wanted), "no table starts with the marker", Id("table_details", "structure"), marker);
                continue;
            }
            var mismatches = new List<string>();
            NumberField(mismatches, wanted, "rows", found, "rows", 0);
            NumberField(mismatches, wanted, "columns", found, "columns", 0);
            NumberField(mismatches, wanted, "header_rows", found, "headerRows", 0);
            if (Has(wanted, "header_background") && Cell(found, 1, 1) is { } first)
                ColorField(mismatches, wanted, "header_background", first, "background");
            foreach (var merge in wanted.TryGetProperty("merges", out var merges) ? merges.EnumerateArray() : Enumerable.Empty<JsonElement>())
            {
                var cell = Cell(found, (int)Number(merge, "row")!.Value, (int)Number(merge, "column")!.Value);
                var spans = cell is { } c ? $"{Text(c, "rowSpan")}x{Text(c, "columnSpan")}" : "missing";
                Field(mismatches, $"merge at {Text(merge, "row")},{Text(merge, "column")}", spans == $"{Text(merge, "row_span")}x{Text(merge, "column_span")}", $"{Text(merge, "row_span")}x{Text(merge, "column_span")}", spans);
            }
            run.Check(name, mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("table_details", "structure"), marker);
        }
    }

    private JsonElement? Cell(JsonElement table, int row, int column)
    {
        if (!table.TryGetProperty("cells", out var rows) || rows.GetArrayLength() < row) return null;
        var cells = rows[row - 1];
        return cells.GetArrayLength() < column ? null : cells[column - 1];
    }

    private async Task ObjectsAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var free = (await agent.JsonAsync("folio_doc_Objects").ConfigureAwait(false)).EnumerateArray().ToList();
        foreach (var wanted in expected)
        {
            var type = Text(wanted, "type");
            var name = $"object {type} {Text(wanted, "text") ?? Text(wanted, "pixel_width") + "x" + Text(wanted, "pixel_height")}";
            var match = free.FirstOrDefault(item => Family(item) is { } family && (type == "shape" ? family is "shape" or "textBox" : family == type) && ObjectMatches(wanted, item));
            if (match.ValueKind == JsonValueKind.Undefined)
            {
                run.Check(name, false, Describe(wanted), free.Count == 0 ? "no object left" : string.Join("; ", free.Select(item => $"{Family(item)} {ObjectText(item)}")), Id("object_details", "placement"));
                continue;
            }
            free.Remove(match);
            var mismatches = new List<string>();
            TextField(mismatches, wanted, "wrap", match, "wrap");
            if (Number(wanted, "rotation") is { } rotation)
            {
                var placed = Number(match, "rotationDegrees") ?? 0;
                var found = placed != 0 ? placed : (match.TryGetProperty("content", out var content) ? Number(content, "rotationDegrees") : null) ?? 0;
                var difference = Math.Abs(((found - rotation) % 360 + 540) % 360 - 180);
                Field(mismatches, "rotationDegrees", difference <= DegreeTolerance, rotation, found);
            }
            run.Check(name, mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? $"{Family(match)} {Text(match, "wrap")} at {Text(match, "xCm")},{Text(match, "yCm")} cm" : string.Join("; ", mismatches), Id("object_details", "placement"), Text(match, "name"));
        }
    }

    private bool ObjectMatches(JsonElement wanted, JsonElement item)
    {
        if (Text(wanted, "text") is { } text) return Contains(ObjectText(item), text);
        if (Number(wanted, "pixel_width") is { } width && item.TryGetProperty("content", out var content))
            return Number(content, "pixelWidth") == width && Number(content, "pixelHeight") == Number(wanted, "pixel_height");
        return true;
    }

    private string? Family(JsonElement item) =>
        item.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object ? Text(content, "type") : Text(item, "type");

    private string ObjectText(JsonElement item) =>
        Text(item, "text") ?? (item.TryGetProperty("content", out var content) ? Text(content, "text") : null) ?? "";

    private async Task CommentsAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var all = (await agent.JsonAsync("folio_doc_Comments").ConfigureAwait(false)).EnumerateArray().ToList();
        var free = all.ToList();
        foreach (var wanted in expected)
        {
            var match = free.FirstOrDefault(comment => Text(comment, "author") == Text(wanted, "author") && Contains(Text(comment, "text"), Text(wanted, "text")));
            if (match.ValueKind == JsonValueKind.Undefined)
            {
                run.Check($"comment by {Text(wanted, "author")}", false, Text(wanted, "text"), "no comment with that author and text", Id("comment_details", "text"));
                continue;
            }
            free.Remove(match);
            var mismatches = new List<string>();
            BoolField(mismatches, wanted, "resolved", match, "resolved");
            if (Text(wanted, "reply_to") is { } parentText)
            {
                var parent = all.FirstOrDefault(comment => Text(comment, "replyTo") is null && Contains(Text(comment, "text"), parentText));
                var parentId = parent.ValueKind == JsonValueKind.Undefined ? null : Text(parent, "id");
                Field(mismatches, "replyTo", parentId is not null && Text(match, "replyTo") == parentId, parentText, Text(match, "replyTo"));
            }
            run.Check($"comment by {Text(wanted, "author")}", mismatches.Count == 0, Text(wanted, "text"),
                mismatches.Count == 0 ? $"on paragraph {Text(match, "paragraph")}" : string.Join("; ", mismatches), Id("comment_details", Has(wanted, "reply_to") ? "reply" : "text"));
        }
    }

    private async Task NotesAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var free = (await agent.JsonAsync("folio_doc_Notes").ConfigureAwait(false)).GetProperty("notes").EnumerateArray().ToList();
        foreach (var wanted in expected)
        {
            var match = free.FirstOrDefault(note => Text(note, "kind") == Text(wanted, "kind") && Contains(Text(note, "text"), Text(wanted, "text")));
            run.Check($"{Text(wanted, "kind")?.ToLowerInvariant()} \"{Text(wanted, "text")}\"", match.ValueKind != JsonValueKind.Undefined, Text(wanted, "kind"),
                match.ValueKind != JsonValueKind.Undefined ? "citation " + Text(match, "citation") : "no note of that kind with that text", Id("note_details", "text"));
            if (match.ValueKind != JsonValueKind.Undefined) free.Remove(match);
        }
    }

    private async Task ChangesAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var actual = (await agent.JsonAsync("folio_doc_Changes").ConfigureAwait(false)).EnumerateArray().Select(change => $"{Text(change, "kind")} by {Text(change, "author")}").ToList();
        foreach (var group in expected.Select(change => $"{Text(change, "kind")} by {Text(change, "author")}").GroupBy(key => key))
        {
            var found = actual.Count(key => key == group.Key);
            run.Check("tracked changes: " + group.Key, found == group.Count(), group.Count(), found, Id("change_details", "count"));
        }
    }

    private async Task FieldsAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var actual = (await agent.JsonAsync("folio_doc_Fields").ConfigureAwait(false)).EnumerateArray().Select(field => Text(field, "kind")).ToList();
        foreach (var group in expected.Select(field => field.GetString()).GroupBy(kind => kind))
        {
            var found = actual.Count(kind => kind == group.Key);
            run.Check($"fields {group.Key} at least", found >= group.Count(), group.Count(), found, Id("fields", "count"));
        }
    }

    private async Task HyperlinksAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var actual = (await agent.JsonAsync("folio_doc_Hyperlinks").ConfigureAwait(false)).EnumerateArray().ToList();
        foreach (var wanted in expected)
        {
            var match = actual.FirstOrDefault(link => Contains(Text(link, "text"), Text(wanted, "text")));
            run.Check($"hyperlink \"{Text(wanted, "text")}\"", match.ValueKind != JsonValueKind.Undefined && Text(match, "target") == Text(wanted, "target"), Text(wanted, "target"),
                match.ValueKind == JsonValueKind.Undefined ? "no hyperlink with that text" : Text(match, "target"), Id("hyperlinks", "target"));
        }
    }

    private async Task BookmarksAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var actual = (await agent.JsonAsync("folio_doc_Bookmarks").ConfigureAwait(false)).EnumerateArray().Select(name => name.GetString()).ToHashSet(StringComparer.Ordinal);
        foreach (var wanted in expected.Select(name => name.GetString()))
            run.Check($"bookmark {wanted}", actual.Contains(wanted), "present", actual.Contains(wanted) ? "present" : "missing", Id("bookmarks", "present"), wanted);
    }

    private async Task ControlsAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var free = (await agent.JsonAsync("folio_doc_ContentControls").ConfigureAwait(false)).EnumerateArray().ToList();
        foreach (var wanted in expected)
        {
            var name = $"content control {Text(wanted, "title")}";
            var match = free.FirstOrDefault(control => Text(control, "tag") == Text(wanted, "tag"));
            if (match.ValueKind == JsonValueKind.Undefined)
            {
                run.Check(name, false, Describe(wanted), "no control with that tag", Id("content_controls", "present"), Text(wanted, "tag"));
                continue;
            }
            free.Remove(match);
            var mismatches = new List<string>();
            TextField(mismatches, wanted, "kind", match, "kind");
            TextField(mismatches, wanted, "title", match, "title");
            if (wanted.TryGetProperty("items", out var items))
            {
                var expectedItems = string.Join("|", items.EnumerateArray().Select(item => item.GetString()));
                var actualItems = match.TryGetProperty("items", out var found) && found.ValueKind == JsonValueKind.Array ? string.Join("|", found.EnumerateArray().Select(item => item.GetString())) : "";
                Field(mismatches, "items", expectedItems == actualItems, expectedItems, actualItems);
            }
            run.Check(name, mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("content_controls", "properties"), Text(wanted, "tag"));
        }
    }

    private async Task SectionsAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var sections = (await agent.JsonAsync("folio_doc_Sections").ConfigureAwait(false)).EnumerateArray().Select(section => (int?)Number(section, "columns")).ToList();
        var pages = (await agent.JsonAsync("folio_doc_PageStyles").ConfigureAwait(false)).EnumerateArray().Select(style => (int?)Number(style, "columns")).ToList();
        foreach (var group in expected.Select(section => (int?)Number(section, "columns")).GroupBy(columns => columns))
        {
            var inSections = sections.Count(columns => columns == group.Key);
            var inPages = pages.Count(columns => columns == group.Key);
            run.Check($"sections with {group.Key} columns", inSections + inPages >= group.Count(), group.Count(),
                $"{inSections} section(s), {inPages} page style(s)", Id("text_sections", "columns"));
        }
    }

    private async Task PageSetupAsync(AgentReader agent, JsonElement page, AppRun run)
    {
        var styles = (await agent.JsonAsync("folio_doc_PageStyles").ConfigureAwait(false)).EnumerateArray().ToList();
        if (styles.Count == 0)
        {
            run.Check("page setup", false, Describe(page), "no page style", Id("page_setup", "style"));
            return;
        }
        var initial = styles.FirstOrDefault(style => Flag(style, "initial"));
        if (initial.ValueKind == JsonValueKind.Undefined) initial = styles[0];
        var mismatches = new List<string>();
        TextField(mismatches, page, "orientation", initial, "orientation");
        if (Number(page, "width_cm") is { } width && Number(page, "height_cm") is { } height)
        {
            var actualWidth = Number(initial, "widthCm") ?? 0;
            var actualHeight = Number(initial, "heightCm") ?? 0;
            var same = Math.Abs(Math.Min(width, height) - Math.Min(actualWidth, actualHeight)) <= CentimetreTolerance
                && Math.Abs(Math.Max(width, height) - Math.Max(actualWidth, actualHeight)) <= CentimetreTolerance;
            Field(mismatches, "page size", same, $"{Show(width)} x {Show(height)} cm", $"{Show(actualWidth)} x {Show(actualHeight)} cm");
        }
        NumberField(mismatches, page, "columns", initial, "columns", 0);
        if (page.TryGetProperty("margins_cm", out var margins) && initial.TryGetProperty("marginsCm", out var found))
            foreach (var side in new[] { "top", "bottom", "start", "end" })
                NumberField(mismatches, margins, side, found, side, CentimetreTolerance);
        if (Has(page, "orientation"))
            run.Check("page setup of " + Text(initial, "name"), mismatches.Count == 0, Describe(page), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("page_setup", "geometry"), Text(initial, "name"));
        foreach (var (key, part, variant) in new[] { ("header", "header", "default"), ("footer", "footer", "default"), ("even_header", "header", "even"), ("first_header", "header", "first") })
        {
            if (Text(page, key) is not { } text) continue;
            var where = styles.FirstOrDefault(style => style.TryGetProperty(part, out var content) && (Contains(Text(content, variant), text) || (variant == "first" && Contains(Text(content, "default"), text))));
            run.Check(key.Replace('_', ' '), where.ValueKind != JsonValueKind.Undefined, text,
                where.ValueKind != JsonValueKind.Undefined ? "in page style " + Text(where, "name") : "in no page style", Id("page_setup", key));
        }
    }

    private async Task StylesAsync(AgentReader agent, IReadOnlyList<JsonElement> expected, AppRun run)
    {
        if (expected.Count == 0) return;
        var actual = (await agent.JsonAsync("folio_doc_StyleInfo", new JsonObject { ["family"] = "paragraph", ["name"] = "" }).ConfigureAwait(false))
            .EnumerateArray().Select(style => StyleKey(Text(style, "name"))).ToHashSet(StringComparer.Ordinal);
        foreach (var wanted in expected.Select(style => style.GetString()))
            run.Check($"paragraph style {wanted}", actual.Contains(StyleKey(wanted)), "present", actual.Contains(StyleKey(wanted)) ? "present" : "missing", Id("styles", "present"), wanted);
    }

    private async Task PropertiesAsync(AgentReader agent, JsonElement expected, AppRun run)
    {
        var info = await agent.JsonAsync("folio_doc_DocumentInfo").ConfigureAwait(false);
        foreach (var name in new[] { "title", "subject", "author" })
            if (Text(expected, name) is { } wanted)
                run.Check("property " + name, Text(info, name) == wanted, wanted, Text(info, name), Id("properties", name));
        if (Text(expected, "keywords") is { } keywords)
        {
            var actual = info.TryGetProperty("keywords", out var found) && found.ValueKind == JsonValueKind.Array
                ? string.Join(", ", found.EnumerateArray().Select(word => word.GetString()))
                : Text(info, "keywords") ?? "";
            var missing = keywords.Split(", ").Where(word => !actual.Contains(word, StringComparison.Ordinal)).ToList();
            run.Check("property keywords", missing.Count == 0, keywords, missing.Count == 0 ? actual : "missing " + string.Join(", ", missing), Id("properties", "keywords"));
        }
    }
}
