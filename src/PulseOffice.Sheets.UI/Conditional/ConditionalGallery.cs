using System.Globalization;
using PulseOffice.Localization;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Values;
using PulseOffice.UI.Commands;

namespace PulseOffice.Sheets.UI.Conditional;

public enum ConditionalValueNeed { None, Number, TwoNumbers, Text, Period, Count }

public sealed record ConditionalGalleryEntry(string Key, string Section, string TitleKey, ConditionalRule Template, ConditionalValueNeed Need);

public interface IConditionalGallery
{
    IReadOnlyList<ConditionalGalleryEntry> Entries { get; }

    ConditionalGalleryEntry? Entry(string? key);

    IReadOnlyList<RibbonChoice> Choices(ITextCatalog texts);

    ConditionalRule Build(ConditionalGalleryEntry entry, IReadOnlyList<CellRange> areas, Worksheet sheet);
}

public sealed class ConditionalGallery : IConditionalGallery
{
    private const int SampleLimit = 20000;
    private static readonly string[] BarColorNames = ["blue", "green", "red", "orange", "lightBlue", "purple"];
    private static readonly CellRange Placeholder = CellRange.Single(CellAddress.First);
    private readonly IConditionalRuleCatalog _catalog;
    private readonly Dictionary<string, ConditionalGalleryEntry> _byKey;

    public ConditionalGallery(IConditionalRuleCatalog catalog, ConditionalPainting painting)
    {
        _catalog = catalog ?? throw new ArgumentNullException(nameof(catalog));
        ArgumentNullException.ThrowIfNull(painting);
        var style = catalog.StyleOf(catalog.StylePresets[0]);
        var entries = new List<ConditionalGalleryEntry>
        {
            Highlight("greaterThan", ConditionOperator.GreaterThan, ConditionalValueNeed.Number, style),
            Highlight("lessThan", ConditionOperator.LessThan, ConditionalValueNeed.Number, style),
            Highlight("between", ConditionOperator.Between, ConditionalValueNeed.TwoNumbers, style),
            Highlight("equal", ConditionOperator.Equal, ConditionalValueNeed.Number, style),
            Highlight("containsText", ConditionOperator.ContainsText, ConditionalValueNeed.Text, style),
            Highlight("dateIs", ConditionOperator.DateIs, ConditionalValueNeed.Period, style),
            Highlight("duplicate", ConditionOperator.Duplicate, ConditionalValueNeed.None, style),
            Ranking("topItems", ConditionOperator.TopItems, ConditionalValueNeed.Count, style),
            Ranking("topPercent", ConditionOperator.TopPercent, ConditionalValueNeed.Count, style),
            Ranking("bottomItems", ConditionOperator.BottomItems, ConditionalValueNeed.Count, style),
            Ranking("bottomPercent", ConditionOperator.BottomPercent, ConditionalValueNeed.Count, style),
            Ranking("aboveAverage", ConditionOperator.AboveAverage, ConditionalValueNeed.None, style),
            Ranking("belowAverage", ConditionOperator.BelowAverage, ConditionalValueNeed.None, style),
        };
        foreach (var gradient in new[] { true, false })
            entries.AddRange(catalog.BarColors.Select(colour => new ConditionalGalleryEntry(
                $"bar.{(gradient ? "gradient" : "solid")}.{colour.TrimStart('#')}", "conditional.kind.dataBar",
                $"conditional.gallery.bar.{(gradient ? "gradient" : "solid")}.{BarColorNames[catalog.BarColors.ToList().IndexOf(colour) % BarColorNames.Length]}",
                new ConditionalRule { Range = Placeholder, Visual = ConditionalVisual.DataBar, BarColorHex = colour, NegativeBarColorHex = catalog.NegativeBarColor, Bar = DataBarOptions.Default with { Gradient = gradient } },
                ConditionalValueNeed.None)));
        entries.AddRange(catalog.ScalePresets.Select(preset => new ConditionalGalleryEntry(
            $"scale.{preset.Key}", "conditional.kind.colorScale", $"conditional.scale.{preset.Key}",
            new ConditionalRule { Range = Placeholder, Visual = ConditionalVisual.ColorScale, ScaleColors = preset.Colors },
            ConditionalValueNeed.None)));
        entries.AddRange(painting.Icons.Names.Where(name => name != ConditionalIconChoice.NoIcons).Select(name => new ConditionalGalleryEntry(
            $"icons.{name}", "conditional.kind.iconSet", $"conditional.iconSet.{name}",
            new ConditionalRule { Range = Placeholder, Visual = ConditionalVisual.IconSet, IconSetName = name },
            ConditionalValueNeed.None)));
        Entries = entries;
        _byKey = entries.ToDictionary(entry => entry.Key, StringComparer.Ordinal);
    }

    public IReadOnlyList<ConditionalGalleryEntry> Entries { get; }

    public ConditionalGalleryEntry? Entry(string? key) => key is not null && _byKey.TryGetValue(key, out var entry) ? entry : null;

    public IReadOnlyList<RibbonChoice> Choices(ITextCatalog texts)
    {
        ArgumentNullException.ThrowIfNull(texts);
        return [.. Entries.Select(entry => new RibbonChoice(entry.Key, Title(entry, texts))
        {
            Thumbnail = new ConditionalRibbonThumbnail(entry.Template),
            Section = texts[entry.Section],
        })];
    }

    public ConditionalRule Build(ConditionalGalleryEntry entry, IReadOnlyList<CellRange> areas, Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(entry);
        ArgumentNullException.ThrowIfNull(sheet);
        var rule = entry.Template with { Range = areas[0], AdditionalRanges = [.. areas.Skip(1)] };
        return entry.Need switch
        {
            ConditionalValueNeed.Number when rule.Operator == ConditionOperator.Equal => rule with { Operands = [Active(sheet, areas)] },
            ConditionalValueNeed.Number => rule with { Operands = [Invariant(Numbers(sheet, areas) is { Count: > 0 } numbers ? numbers.Average() : 0)] },
            ConditionalValueNeed.TwoNumbers => rule with { Operands = Thirds(Numbers(sheet, areas)) },
            ConditionalValueNeed.Text => rule with { Operands = [FirstText(sheet, areas)] },
            ConditionalValueNeed.Count => rule with { Operands = ["10"] },
            _ => rule,
        };
    }

    private ConditionalGalleryEntry Highlight(string key, ConditionOperator op, ConditionalValueNeed need, Styling.CellStyle style) =>
        new($"highlight.{key}", "conditional.gallery.highlight", $"conditional.gallery.{key}",
            new ConditionalRule { Range = Placeholder, Operator = op, Style = style }, need);

    private ConditionalGalleryEntry Ranking(string key, ConditionOperator op, ConditionalValueNeed need, Styling.CellStyle style) =>
        new($"top.{key}", "conditional.gallery.topBottom", $"conditional.gallery.{key}",
            new ConditionalRule { Range = Placeholder, Operator = op, Style = style }, need);

    private string Title(ConditionalGalleryEntry entry, ITextCatalog texts)
    {
        return texts.Contains(entry.TitleKey) ? texts[entry.TitleKey] : entry.Template.IconSetName;
    }

    private List<double> Numbers(Worksheet sheet, IReadOnlyList<CellRange> areas) =>
        [.. areas.SelectMany(sheet.NonEmptyCellsIn).Take(SampleLimit).Select(cell => sheet.GetValue(cell.Key))
            .Where(value => value.Kind == ValueKind.Number).Select(value => value.AsNumber())];

    private string Active(Worksheet sheet, IReadOnlyList<CellRange> areas)
    {
        var value = sheet.GetValue(areas[0].Start);
        return value.Kind switch
        {
            ValueKind.Number => Invariant(value.AsNumber()),
            ValueKind.Text => value.AsText(),
            _ => Numbers(sheet, areas) is { Count: > 0 } numbers ? Invariant(numbers[0]) : "0",
        };
    }

    private string FirstText(Worksheet sheet, IReadOnlyList<CellRange> areas) =>
        areas.SelectMany(sheet.NonEmptyCellsIn).Take(SampleLimit).Select(cell => sheet.GetValue(cell.Key))
            .FirstOrDefault(value => value.Kind == ValueKind.Text).AsText();

    private IReadOnlyList<string> Thirds(List<double> numbers)
    {
        if (numbers.Count == 0) return ["0", "0"];
        var low = numbers.Min();
        var span = numbers.Max() - low;
        return [Invariant(Math.Round(low + span / 3, 2)), Invariant(Math.Round(low + span * 2 / 3, 2))];
    }

    private string Invariant(double number) => Math.Round(number, 2).ToString(CultureInfo.InvariantCulture);
}
