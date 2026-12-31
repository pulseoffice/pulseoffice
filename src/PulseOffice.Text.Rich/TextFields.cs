using System.Globalization;
using PulseOffice.Foundation.Text;

namespace PulseOffice.Text.Rich;

public readonly record struct TextFields(
    int Number, DateTime Now, int Count = 0, string Title = "", string Author = "", string FileName = "", string? Language = null);

public interface IFieldClockFormatter
{
    string Format(TextFieldKind kind, DateTime moment, string? pattern, CultureInfo culture);
}

public sealed class FieldClockFormatter(ILanguageDatePatterns dates) : IFieldClockFormatter
{
    public FieldClockFormatter() : this(new LanguageDatePatterns())
    {
    }

    public string Format(TextFieldKind kind, DateTime moment, string? pattern, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var fallback = kind == TextFieldKind.Time ? "t" : "d";
        if (string.IsNullOrEmpty(pattern)) return moment.ToString(fallback, culture);
        try
        {
            return dates.Render(moment, Extended(OfTheLanguage(pattern, culture), moment, culture), culture);
        }
        catch (FormatException)
        {
            return moment.ToString(fallback, culture);
        }
    }

    private string OfTheLanguage(string pattern, CultureInfo culture) => pattern switch
    {
        DateFieldFormats.LanguageDayMonthYear => dates.DayMonthYear(culture),
        DateFieldFormats.LanguageMonthShortYear => dates.MonthShortYear(culture),
        _ => pattern,
    };

    private string Extended(string pattern, DateTime moment, CultureInfo culture)
    {
        if (pattern.IndexOfAny(['Q', 'W']) < 0) return pattern;
        var builder = new System.Text.StringBuilder();
        var i = 0;
        while (i < pattern.Length)
        {
            var c = pattern[i];
            if (c is '\'' or '"')
            {
                var end = pattern.IndexOf(c, i + 1);
                if (end < 0) end = pattern.Length - 1;
                builder.Append(pattern, i, end - i + 1);
                i = end + 1;
                continue;
            }
            if (c == '\\' && i + 1 < pattern.Length)
            {
                builder.Append(pattern, i, 2);
                i += 2;
                continue;
            }
            if (c is 'Q' or 'W')
            {
                var run = 1;
                while (i + run < pattern.Length && pattern[i + run] == c) run++;
                var value = c == 'Q'
                    ? "Q" + ((moment.Month - 1) / 3 + 1).ToString(culture)
                    : culture.DateTimeFormat.Calendar.GetWeekOfYear(moment, culture.DateTimeFormat.CalendarWeekRule, culture.DateTimeFormat.FirstDayOfWeek).ToString(run >= 2 ? "00" : "0", culture);
                builder.Append('\'').Append(value).Append('\'');
                i += run;
                continue;
            }
            builder.Append(c);
            i++;
        }
        return builder.ToString();
    }
}

public sealed class TextFieldResolver
{
    private readonly ITextCultures _cultures;
    private readonly IReadOnlyDictionary<TextFieldKind, Func<TextFields, string?, CultureInfo, string>> _values;

    public TextFieldResolver() : this(new FieldClockFormatter(), new TextCultures())
    {
    }

    public TextFieldResolver(IFieldClockFormatter clock, ITextCultures cultures)
    {
        ArgumentNullException.ThrowIfNull(clock);
        _cultures = cultures ?? throw new ArgumentNullException(nameof(cultures));
        _values = new Dictionary<TextFieldKind, Func<TextFields, string?, CultureInfo, string>>
        {
            [TextFieldKind.SlideNumber] = (fields, _, culture) => fields.Number.ToString(culture),
            [TextFieldKind.Date] = (fields, format, culture) => clock.Format(TextFieldKind.Date, fields.Now, format, culture),
            [TextFieldKind.Time] = (fields, format, culture) => clock.Format(TextFieldKind.Time, fields.Now, format, culture),
            [TextFieldKind.SlideCount] = (fields, _, culture) => fields.Count.ToString(culture),
            [TextFieldKind.SlideTitle] = (fields, _, _) => fields.Title ?? string.Empty,
            [TextFieldKind.Author] = (fields, _, _) => fields.Author ?? string.Empty,
            [TextFieldKind.FileName] = (fields, _, _) => fields.FileName ?? string.Empty,
        };
    }

    public string Resolve(TextFieldKind kind, TextFields fields) => Resolve(kind, fields, null, null);

    public string Resolve(TextRun run, TextFields fields) => Resolve(run.Field, fields, run.FieldDetail?.Format, run.Language);

    private string Resolve(TextFieldKind kind, TextFields fields, string? format, string? language) =>
        _values.TryGetValue(kind, out var value) ? value(fields, format, _cultures.For(language, fields.Language)) : string.Empty;
}

public sealed record DateFieldFormat(string Type, TextFieldKind Kind, string Pattern, bool Exact = true);

public interface IDateFieldFormats
{
    string TypeOf(TextFieldKind kind, string? pattern);

    string? PatternOf(string type);

    bool Reaches(TextFieldKind kind, string? pattern);
}

public sealed class DateFieldFormats : IDateFieldFormats
{
    public const string LanguageDayMonthYear = "d' 'MMMM' 'yyyy";

    public const string LanguageMonthShortYear = "MMMM' 'yy";

    private readonly IReadOnlyList<DateFieldFormat> _table =
    [
        new("datetime1", TextFieldKind.Date, "d"),
        new("datetime2", TextFieldKind.Date, "D"),
        new("datetime3", TextFieldKind.Date, LanguageDayMonthYear),
        new("datetime4", TextFieldKind.Date, "MMMM' 'd', 'yyyy"),
        new("datetime5", TextFieldKind.Date, "d'-'MMM'-'yy"),
        new("datetime6", TextFieldKind.Date, LanguageMonthShortYear),
        new("datetime7", TextFieldKind.Date, "MMM'-'yy"),
        new("datetime8", TextFieldKind.Date, "MM'/'dd'/'yyyy' 'h':'mm tt"),
        new("datetime9", TextFieldKind.Date, "MM'/'dd'/'yyyy' 'h':'mm':'ss tt"),
        new("datetime10", TextFieldKind.Time, "t"),
        new("datetime11", TextFieldKind.Time, "T"),
        new("datetime12", TextFieldKind.Time, "h':'mm tt"),
        new("datetime13", TextFieldKind.Time, "h':'mm':'ss tt"),
        new("datetime", TextFieldKind.Date, "d", Exact: false),
        new("datetimeFigureOut", TextFieldKind.Date, "d", Exact: false),
        new("datetime1", TextFieldKind.Date, "dd'.'MM'.'yy", Exact: false),
        new("datetime1", TextFieldKind.Date, "dd'.'MM'.'yyyy", Exact: false),
        new("datetime5", TextFieldKind.Date, "d'. 'MMM' 'yyyy", Exact: false),
        new("datetime3", TextFieldKind.Date, "d'. 'MMMM' 'yyyy", Exact: false),
        new("datetime3", TextFieldKind.Date, "d MMMM yyyy", Exact: false),
        new("datetime6", TextFieldKind.Date, "MMMM yy", Exact: false),
        new("datetime2", TextFieldKind.Date, "ddd', 'd'. 'MMMM' 'yyyy", Exact: false),
        new("datetime2", TextFieldKind.Date, "dddd', 'd'. 'MMMM' 'yyyy", Exact: false),
        new("datetime10", TextFieldKind.Time, "H':'mm", Exact: false),
        new("datetime11", TextFieldKind.Time, "H':'mm':'ss", Exact: false),
        new("datetime11", TextFieldKind.Time, "H':'mm':'ss.ff", Exact: false),
        new("datetime13", TextFieldKind.Time, "h':'mm':'ss.ff tt", Exact: false),
    ];

    public string TypeOf(TextFieldKind kind, string? pattern) =>
        Row(kind, pattern)?.Type ?? Default(kind).Type;

    public string? PatternOf(string type)
    {
        var row = _table.FirstOrDefault(entry => entry.Type == type && entry.Exact) ?? _table.FirstOrDefault(entry => entry.Type == type);
        return row is null || row.Pattern == Default(row.Kind).Pattern ? null : row.Pattern;
    }

    public bool Reaches(TextFieldKind kind, string? pattern) =>
        string.IsNullOrEmpty(pattern) || Row(kind, pattern) is { Exact: true };

    private DateFieldFormat? Row(TextFieldKind kind, string? pattern) =>
        string.IsNullOrEmpty(pattern)
            ? Default(kind)
            : _table.FirstOrDefault(entry => entry.Pattern == pattern && entry.Exact)
              ?? _table.FirstOrDefault(entry => entry.Pattern == pattern);

    private DateFieldFormat Default(TextFieldKind kind) =>
        _table.First(entry => entry.Exact && entry.Kind == (kind == TextFieldKind.Time ? TextFieldKind.Time : TextFieldKind.Date));
}
