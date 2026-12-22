using System.Globalization;
using System.Text;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Layout.Flow;

public sealed record ListPlacement(string Label, double ExtraMargin, double LabelPosition)
{
    public bool FollowedByTab { get; init; } = true;

    public ListBulletPicture? Picture { get; init; }

    public ListNumberAlignment Alignment { get; init; }

    public bool Superscript { get; init; }

    public string Key => (Superscript ? "\uFFFDsup" : string.Empty) + (Alignment == ListNumberAlignment.Left ? string.Empty : "\uFFFD" + Alignment) + (Picture is null ? Label : Label + "\uFFFC" + System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(Picture).ToString(CultureInfo.InvariantCulture));
}

public interface INumberFormatter
{
    NumberFormat Format { get; }

    string Render(int value);

    string Render(int value, string? language) => Render(value);
}

public sealed class ArabicNumbers : INumberFormatter
{
    public NumberFormat Format => NumberFormat.Arabic;

    public string Render(int value) => value.ToString(CultureInfo.InvariantCulture);
}

public sealed class LetterNumbers(bool upper) : INumberFormatter
{
    private const int LongestRepetition = 30;

    public NumberFormat Format => upper ? NumberFormat.UpperLetter : NumberFormat.LowerLetter;

    public string Render(int value)
    {
        if (value <= 0) return string.Empty;
        if ((value - 1) / 26 >= LongestRepetition) return value.ToString(CultureInfo.InvariantCulture);
        var letter = (char)((upper ? 'A' : 'a') + (value - 1) % 26);
        return new string(letter, (value - 1) / 26 + 1);
    }
}

public sealed class RomanNumbers(bool upper) : INumberFormatter
{
    private readonly (int Value, string Symbol)[] _symbols =
    [
        (1000, "m"), (900, "cm"), (500, "d"), (400, "cd"), (100, "c"), (90, "xc"),
        (50, "l"), (40, "xl"), (10, "x"), (9, "ix"), (5, "v"), (4, "iv"), (1, "i"),
    ];

    public NumberFormat Format => upper ? NumberFormat.UpperRoman : NumberFormat.LowerRoman;

    public string Render(int value)
    {
        var builder = new StringBuilder();
        var rest = Math.Clamp(value, 0, 3999);
        foreach (var (amount, symbol) in _symbols)
        {
            while (rest >= amount)
            {
                builder.Append(symbol);
                rest -= amount;
            }
        }
        return upper ? builder.ToString().ToUpperInvariant() : builder.ToString();
    }
}

public sealed class SystemNumbers(NumberFormat format, NumberSystem system, INumberSystems systems) : INumberFormatter
{
    public NumberFormat Format => format;

    public string Render(int value) => systems.Render(system, value);

    public string Render(int value, string? language) => systems.Render(system, value, language);
}

public interface IListLabeling
{
    IReadOnlyList<ListPlacement?> Place(StyleSheet sheet, IReadOnlyList<TextParagraph> paragraphs, string? language = null);
}

public sealed class ListLabeling(IListLabels flagLabels, IEnumerable<INumberFormatter> formatters, LayoutOptions options, IBulletGlyphs glyphs) : IListLabeling
{
    private const string ThreadPrefix = "\u0001";

    private readonly IReadOnlyDictionary<NumberFormat, INumberFormatter> _formatters = formatters.ToDictionary(formatter => formatter.Format);

    public IReadOnlyList<ListPlacement?> Place(StyleSheet sheet, IReadOnlyList<TextParagraph> paragraphs, string? language = null)
    {
        var flags = flagLabels.For(paragraphs);
        var counters = new Dictionary<string, int?[]>(StringComparer.Ordinal);
        var result = new ListPlacement?[paragraphs.Count];
        for (var i = 0; i < paragraphs.Count; i++)
        {
            var paragraph = paragraphs[i];
            var style = sheet.List.Find(paragraph.ListStyleName);
            if (style is not null)
            {
                result[i] = paragraph.ListHeader ? Header(style, paragraph) : Styled(style, paragraph, counters, Language(paragraph, language));
                continue;
            }
            if (!paragraph.IsListItem && !paragraph.ListSuppressed && paragraph.OutlineLevel is { } outline && outline is > 0 and <= ListStyle.LevelCount
                && sheet.Outline.Level(outline - 1).Format != NumberFormat.None)
            {
                result[i] = Styled(sheet.Outline, paragraph with { BulletLevel = outline - 1 }, counters, Language(paragraph, language));
                continue;
            }
            if (!paragraph.IsListItem) continue;
            var indent = options.ListIndentPerLevel;
            result[i] = new ListPlacement(flags[i], indent * (Math.Clamp(paragraph.BulletLevel, 0, ListStyle.LevelCount - 1) + 1), -indent);
        }
        return result;
    }

    private string? Language(TextParagraph paragraph, string? fallback) =>
        paragraph.Runs.Select(run => run.Language).FirstOrDefault(value => value is not null) ?? fallback;

    private ListPlacement Styled(ListStyle style, TextParagraph paragraph, Dictionary<string, int?[]> counters, string? language)
    {
        var level = Math.Clamp(paragraph.BulletLevel, 0, Math.Max(0, Math.Min(style.Levels.Count, ListStyle.LevelCount) - 1));
        var definition = style.Level(level);
        var key = paragraph.ListId is { } thread ? ThreadPrefix + thread : style.Name;
        if (!counters.TryGetValue(key, out var counts))
        {
            counts = new int?[ListStyle.LevelCount];
            counters[key] = counts;
        }
        var start = definition.StartAt;
        counts[level] = paragraph.ListRestart is { } restart ? restart : counts[level] is { } previous ? previous + 1 : start;
        for (var deeper = level + 1; deeper < counts.Length; deeper++)
            if (Restarts(style.Level(deeper), level)) counts[deeper] = null;
        var label = definition.Format switch
        {
            NumberFormat.None => string.Empty,
            NumberFormat.Bullet => definition.Bullet.Length == 0 ? string.Empty : glyphs.Shown(new BulletSymbol(definition.Bullet) { Font = definition.BulletFont }, BulletMarker.Symbol),
            _ => definition.Prefix + Numbers(style, counts, level, definition.DisplayLevels, language) + definition.Suffix,
        };
        if (definition.Follow == ListLabelFollow.Space && label.Length > 0) label += " ";
        return new ListPlacement(label, definition.Indent + definition.Hanging, -definition.Hanging)
        {
            FollowedByTab = definition.Follow == ListLabelFollow.Tab,
            Picture = definition.Format == NumberFormat.Bullet && definition.Picture is { Data.Length: > 0 } picture ? picture : null,
            Alignment = definition.Alignment,
        };
    }

    private static bool Restarts(ListLevel deeper, int used) => deeper.RestartAfter is not { } after || used < after;

    private ListPlacement Header(ListStyle style, TextParagraph paragraph)
    {
        var definition = style.Level(Math.Clamp(paragraph.BulletLevel, 0, Math.Max(0, Math.Min(style.Levels.Count, ListStyle.LevelCount) - 1)));
        return new ListPlacement(string.Empty, definition.Indent + definition.Hanging, 0);
    }

    private string Numbers(ListStyle style, int?[] counts, int level, int display, string? language)
    {
        var first = Math.Max(0, level - Math.Max(1, display) + 1);
        var parts = new List<string>();
        var definition = style.Level(level);
        var legal = definition.Legal;
        for (var l = first; l <= level; l++)
        {
            var format = legal ? NumberFormat.Arabic : style.Level(l).Format;
            var value = counts[l] ?? style.Level(l).StartAt;
            parts.Add(_formatters.TryGetValue(format, out var formatter) ? formatter.Render(value, language) : value.ToString(CultureInfo.InvariantCulture));
        }
        var label = new StringBuilder();
        for (var part = 0; part < parts.Count; part++)
        {
            if (part > 0) label.Append(definition.SeparatorAt(part - 1));
            label.Append(parts[part]);
        }
        return label.ToString();
    }
}
