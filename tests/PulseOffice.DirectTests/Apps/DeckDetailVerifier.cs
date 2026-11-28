using System.Text.Json;
using System.Text.Json.Nodes;
using PulseOffice.DirectTests.Results;

namespace PulseOffice.DirectTests.Apps;

public sealed class DeckDetailVerifier : DetailVerifier
{
    private const double DegreeTolerance = 1;

    protected override string Module => "deck";

    public override async Task VerifyAsync(AgentReader agent, IReadOnlyDictionary<string, JsonElement> details, AppRun run)
    {
        var shapes = new Dictionary<int, List<JsonElement>>();
        async Task<List<JsonElement>> ShapesAsync(int slide)
        {
            if (!shapes.TryGetValue(slide, out var list))
                shapes[slide] = list = [.. (await agent.JsonAsync("deck_deck_Shapes", Slide(slide)).ConfigureAwait(false)).EnumerateArray()];
            return list;
        }

        foreach (var wanted in Items(details, "slide_details"))
        {
            var slide = SlideOf(wanted);
            var info = await agent.JsonAsync("deck_deck_SlideInfo", Slide(slide)).ConfigureAwait(false);
            var mismatches = new List<string>();
            BoolField(mismatches, wanted, "hidden", info, "hidden");
            TextField(mismatches, wanted, "layout", info, "layout");
            run.Check($"slide {slide}", mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("slide_details", "layout"), $"slide {slide}");
        }

        foreach (var wanted in Items(details, "shape_details"))
        {
            var slide = SlideOf(wanted);
            var list = await ShapesAsync(slide).ConfigureAwait(false);
            if (Text(wanted, "type") == "group")
            {
                var children = (int)(Number(wanted, "children") ?? 0);
                var counts = (await agent.JsonAsync("deck_deck_Groups", Slide(slide)).ConfigureAwait(false)).EnumerateArray()
                    .Select(group => group.GetProperty("children").GetInt32())
                    .Concat(list.Where(shape => Text(shape, "type") == "group")
                        .Select(group => group.TryGetProperty("content", out var content) && content.TryGetProperty("children", out var items) ? items.GetArrayLength() : -1))
                    .ToList();
                run.Check($"group of {children} on slide {slide}", counts.Contains(children), children, counts.Count == 0 ? "no group" : string.Join(", ", counts), Id("shape_details", "group"), $"slide {slide}");
                continue;
            }
            if (Text(wanted, "type") == "media")
            {
                var media = list.Where(shape => Text(shape, "type") == "media").ToList();
                run.Check($"media on slide {slide}", media.Count > 0, "media", media.Count == 0 ? "no media" : string.Join(", ", media.Select(item => $"{Text(item, "mediaKind")} {Text(item, "mimeType")}")), Id("shape_details", "media"), $"slide {slide}");
                continue;
            }
            var text = Text(wanted, "text");
            var name = $"shape \"{text}\" on slide {slide}";
            var match = list.FirstOrDefault(shape => Contains(Text(shape, "text"), text));
            if (match.ValueKind == JsonValueKind.Undefined)
            {
                run.Check(name, false, Describe(wanted), "no shape with that text", Id("shape_details", "geometry"), $"slide {slide}");
                continue;
            }
            var mismatches = new List<string>();
            if (Number(wanted, "rotation") is { } rotation)
            {
                var found = Number(match, "rotationDegrees") ?? 0;
                var difference = Math.Abs(((found - rotation) % 360 + 540) % 360 - 180);
                Field(mismatches, "rotationDegrees", difference <= DegreeTolerance, rotation, found);
            }
            run.Check(name, mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? $"{Text(match, "type")} at {Text(match, "xCm")},{Text(match, "yCm")} cm" : string.Join("; ", mismatches), Id("shape_details", "geometry"), $"slide {slide}");
        }

        var runs = Items(details, "runs");
        if (runs.Count > 0)
        {
            var readable = new List<(string Where, JsonElement Run)>();
            var drawn = new List<string>();
            foreach (var slide in runs.Select(SlideOf).Distinct())
                foreach (var shape in await ShapesAsync(slide).ConfigureAwait(false))
                {
                    var paragraphs = shape.TryGetProperty("paragraphs", out var direct) ? direct
                        : shape.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Object && content.TryGetProperty("paragraphs", out var drawnParagraphs) ? drawnParagraphs
                        : default;
                    if (paragraphs.ValueKind == JsonValueKind.Array)
                        readable.AddRange(paragraphs.EnumerateArray().SelectMany(paragraph => paragraph.TryGetProperty("runs", out var items) ? items.EnumerateArray() : Enumerable.Empty<JsonElement>()).Select(item => ($"slide {slide}", item)));
                    else if (Text(shape, "text") is { Length: > 0 } text) drawn.Add(text);
                }
            CheckRuns(run, runs, readable, wanted => drawn.Any(text => Contains(text, Text(wanted, "text"))) ? "the text sits in a drawn shape that the agent describes without paragraphs" : null);
        }

        foreach (var wanted in Items(details, "paragraph_details"))
        {
            var slide = SlideOf(wanted);
            var text = Text(wanted, "text");
            var paragraph = (await ShapesAsync(slide).ConfigureAwait(false))
                .Where(shape => shape.TryGetProperty("paragraphs", out var items) && items.ValueKind == JsonValueKind.Array)
                .SelectMany(shape => shape.GetProperty("paragraphs").EnumerateArray())
                .FirstOrDefault(item => Contains(Text(item, "text"), text));
            if (paragraph.ValueKind == JsonValueKind.Undefined)
            {
                run.Check($"paragraph \"{text}\" on slide {slide}", false, Describe(wanted), "no text paragraph contains the text", Id("paragraph_details", "align"), $"slide {slide}");
                continue;
            }
            var mismatches = new List<string>();
            TextField(mismatches, wanted, "align", paragraph, "align");
            run.Check($"paragraph \"{text}\" on slide {slide}", mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("paragraph_details", "align"), $"slide {slide}");
        }

        foreach (var wanted in Items(details, "transition_details"))
        {
            var slide = SlideOf(wanted);
            var found = await agent.JsonAsync("deck_deck_Transition", Slide(slide)).ConfigureAwait(false);
            var kind = Text(found, "kind");
            var expected = Text(wanted, "kind");
            run.Check($"transition on slide {slide}", expected is null ? kind != "None" : kind == expected, expected ?? "any", $"{kind} {Text(found, "direction")} {Text(found, "durationMs")} ms", Id("transition_details", "kind"), $"slide {slide}");
        }

        foreach (var wanted in Items(details, "background_details"))
        {
            var slide = SlideOf(wanted);
            var found = await agent.JsonAsync("deck_deck_Background", Slide(slide)).ConfigureAwait(false);
            var color = Text(found, "color");
            var expected = Text(wanted, "color");
            run.Check($"background of slide {slide}", expected is null ? color is not null || Text(found, "hasImage") == "true" : string.Equals(color?.TrimStart('#'), expected.TrimStart('#'), StringComparison.OrdinalIgnoreCase), expected ?? "any", $"{Text(found, "fill")} {color}", Id("background_details", "color"), $"slide {slide}");
        }

        foreach (var group in Items(details, "animation_details").GroupBy(SlideOf))
        {
            var found = (await agent.JsonAsync("deck_deck_Animations", Slide(group.Key)).ConfigureAwait(false)).EnumerateArray().Select(AnimationKey).ToList();
            var expected = group.Select(AnimationKey).ToList();
            var same = expected.Order(StringComparer.Ordinal).SequenceEqual(found.Order(StringComparer.Ordinal));
            run.Check($"animations on slide {group.Key}", same, string.Join(", ", expected), string.Join(", ", found), Id("animation_details", "effects"), $"slide {group.Key}");
        }

        foreach (var wanted in Items(details, "table_details"))
        {
            var slide = SlideOf(wanted);
            var name = $"table \"{Text(wanted, "marker")}\" on slide {slide}";
            var table = (await ShapesAsync(slide).ConfigureAwait(false)).FirstOrDefault(shape => Text(shape, "type") == "table");
            if (table.ValueKind == JsonValueKind.Undefined)
            {
                run.Check(name, false, Describe(wanted), "no table on the slide", Id("table_details", "structure"), $"slide {slide}");
                continue;
            }
            var content = table.GetProperty("content");
            var mismatches = new List<string>();
            NumberField(mismatches, wanted, "rows", content, "rows", 0);
            NumberField(mismatches, wanted, "columns", content, "columns", 0);
            var first = content.TryGetProperty("cells", out var cells) && cells.GetArrayLength() > 0 && cells[0].GetArrayLength() > 0 ? cells[0][0].GetString() : null;
            Field(mismatches, "first cell", Contains(first, Text(wanted, "marker")), Text(wanted, "marker"), first);
            run.Check(name, mismatches.Count == 0, Describe(wanted), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("table_details", "structure"), $"slide {slide}");
        }

        foreach (var group in Items(details, "comment_details").GroupBy(SlideOf))
        {
            var free = (await agent.JsonAsync("deck_deck_Comments", Slide(group.Key)).ConfigureAwait(false)).EnumerateArray().ToList();
            foreach (var wanted in group)
            {
                var match = free.FirstOrDefault(comment => Text(comment, "author") == Text(wanted, "author") && Contains(Text(comment, "text"), Text(wanted, "text")));
                run.Check($"comment by {Text(wanted, "author")} on slide {group.Key}", match.ValueKind != JsonValueKind.Undefined, Text(wanted, "text"),
                    match.ValueKind != JsonValueKind.Undefined ? "found" : "no comment with that author and text", Id("comment_details", "text"), $"slide {group.Key}");
                if (match.ValueKind != JsonValueKind.Undefined) free.Remove(match);
            }
        }

        var sections = Items(details, "slide_sections");
        if (sections.Count > 0)
        {
            var found = (await agent.JsonAsync("deck_deck_Sections").ConfigureAwait(false)).EnumerateArray()
                .Select(section => $"{Text(section, "name")} [{string.Join(",", section.GetProperty("slides").EnumerateArray().Select(slide => slide.GetInt32()))}]").ToList();
            var expected = sections.Select(section => $"{Text(section, "name")} [{string.Join(",", section.GetProperty("slides").EnumerateArray().Select(slide => slide.GetInt32()))}]").ToList();
            run.Check("sections", expected.SequenceEqual(found), string.Join("; ", expected), string.Join("; ", found), Id("slide_sections", "names"));
        }

        if (Item(details, "show") is { } show)
        {
            var settings = await agent.JsonAsync("deck_deck_ShowSettings").ConfigureAwait(false);
            var mismatches = new List<string>();
            NumberField(mismatches, show, "slide_width_cm", settings, "slideWidthCm", CentimetreTolerance);
            NumberField(mismatches, show, "slide_height_cm", settings, "slideHeightCm", CentimetreTolerance);
            run.Check("slide size", mismatches.Count == 0, Describe(show), mismatches.Count == 0 ? "matches" : string.Join("; ", mismatches), Id("show", "size"));
        }

        foreach (var key in details.Keys.Where(key => key is "paragraphs" or "object_details" or "note_details" or "change_details" or "fields" or "hyperlinks" or "bookmarks" or "content_controls" or "text_sections" or "page_setup" or "styles" or "properties"))
            run.Unverifiable(key, details[key].GetRawText(), "not a text document", $"deck.{key}.module");
    }

    private string AnimationKey(JsonElement effect)
    {
        var trigger = Text(effect, "trigger");
        var delay = Number(effect, "delay_ms") ?? Number(effect, "delayMs");
        return $"{Text(effect, "category")}/{trigger ?? "OnClick"}/{Show(delay ?? 0)} ms";
    }

    private int SlideOf(JsonElement element) => (int)(Number(element, "slide") ?? 1);

    private JsonObject Slide(int slide) => new() { ["slide"] = slide };
}
