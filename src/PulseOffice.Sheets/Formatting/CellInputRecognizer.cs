using System.Globalization;
using PulseOffice.Foundation.Text;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Formatting;

public sealed record RecognizedInput(CellValue Value, string? FormatCode)
{
    public bool AssumesCurrentYear { get; init; }
}

public interface ICellInputRecognizer
{
    RecognizedInput Recognize(string typed);

    RecognizedInput Recognize(string typed, CultureInfo culture);
}

public sealed class CellInputRecognizer(ISpreadsheetLocale locale, ISystemDateCode systemDates, IDateEpoch epochs, TimeProvider clock) : ICellInputRecognizer
{
    public CellInputRecognizer(ISpreadsheetLocale locale, ISystemDateCode systemDates, IDateEpoch epochs) : this(locale, systemDates, epochs, TimeProvider.System) { }

    public CellInputRecognizer(ISpreadsheetLocale locale, ISystemDateCode systemDates) : this(locale, systemDates, new AmbientDateEpoch()) { }

    public CellInputRecognizer(ISpreadsheetLocale locale) : this(locale, new SystemDateCode()) { }

    private const string Euro = "€";
    private const string EuroFormat = "#,##0.00 \"€\"";
    private const NumberStyles PlainStyles =
        NumberStyles.AllowLeadingWhite | NumberStyles.AllowTrailingWhite |
        NumberStyles.AllowLeadingSign | NumberStyles.AllowDecimalPoint | NumberStyles.AllowExponent;
    private const string ScientificFormat = "0.00E+00";
    private const NumberStyles GroupedStyles = PlainStyles | NumberStyles.AllowThousands;

    private static readonly string[] IsoDates = ["yyyy-MM-dd", "yyyy-M-d"];
    private static readonly string[] NamedDayMonths = ["d-MMM", "d MMM", "MMM d", "d-MMMM", "d MMMM", "MMMM d"];
    private static readonly string[] NamedFullDates = ["d-MMM-yyyy", "d MMM yyyy", "MMM d yyyy", "d-MMMM-yyyy", "d MMMM yyyy", "MMMM d yyyy"];
    private static readonly string[] Times = [@"h\:mm", @"hh\:mm"];
    private static readonly string[] TimesWithSeconds = [@"h\:mm\:ss", @"hh\:mm\:ss"];

    private readonly PercentNotation _percents = new();

    public CellInputRecognizer() : this(new SystemSpreadsheetLocale()) { }

    private DateTime Epoch => epochs.Current.ToDateTime(TimeOnly.MinValue);

    public RecognizedInput Recognize(string typed) => Recognize(typed, locale.Culture);

    public RecognizedInput Recognize(string typed, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(typed);
        ArgumentNullException.ThrowIfNull(culture);
        if (typed.Length == 0) return new RecognizedInput(CellValue.Empty, null);

        var text = typed.Trim();

        if (Logical(text, culture) is { } logical) return new RecognizedInput(CellValue.Boolean(logical), null);
        if (text.StartsWith('#') && new CultureErrorNames(culture).Parse(text) is { } error) return new RecognizedInput(CellValue.FromError(error), null);
        if (double.TryParse(text, PlainStyles, culture, out var plain) && double.IsFinite(plain))
            return new RecognizedInput(CellValue.Number(plain), text.Contains('e', StringComparison.OrdinalIgnoreCase) ? ScientificFormat : null);

        return Grouped(text, culture)
            ?? Percent(text, culture)
            ?? Currency(text, culture)
            ?? Time(text)
            ?? Date(text, culture)
            ?? DayMonth(text, culture)
            ?? NamedDate(text, culture)
            ?? Moment(text, culture)
            ?? new RecognizedInput(CellValue.Text(typed), null);
    }

    private bool? Logical(string text, CultureInfo culture)
    {
        if (text.Equals("TRUE", StringComparison.OrdinalIgnoreCase)) return true;
        if (text.Equals("FALSE", StringComparison.OrdinalIgnoreCase)) return false;
        return SpreadsheetVocabulary.Shared.For(culture.Name).Logical(text, out var value) ? value : null;
    }

    private RecognizedInput? Grouped(string text, CultureInfo culture)
    {
        var group = culture.NumberFormat.NumberGroupSeparator;
        if (group is { Length: 1 } && char.IsWhiteSpace(group[0])) text = text.Replace(' ', group[0]);
        if (group.Length == 0 || !text.Contains(group, StringComparison.Ordinal)) return null;
        if (!WellGrouped(text, culture)) return null;
        if (!double.TryParse(text, GroupedStyles, culture, out var number) || !double.IsFinite(number)) return null;
        var decimals = text.Contains(culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
        return new RecognizedInput(CellValue.Number(number), decimals ? "#,##0.00" : "#,##0");
    }

    private bool WellGrouped(string text, CultureInfo culture)
    {
        var integral = text.Split(culture.NumberFormat.NumberDecimalSeparator)[0].TrimStart('-', '+', ' ');
        var groups = integral.Split(culture.NumberFormat.NumberGroupSeparator);
        var sizes = culture.NumberFormat.NumberGroupSizes;
        if (groups[0].Length is < 1 or > 3) return false;
        var tail = groups.Skip(1).Reverse().ToList();
        return HasSizes([3]) || sizes is [3, 2] && groups[0].Length <= 2 && HasSizes(sizes);

        bool HasSizes(int[] expected) => tail.Select((part, position) => part.Length == expected[Math.Min(position, expected.Length - 1)] && part.All(char.IsAsciiDigit)).All(fits => fits);
    }

    private RecognizedInput? Percent(string text, CultureInfo culture)
    {
        if (_percents.Read(text, culture) is not { Number: var body } percent) return null;
        if (!double.TryParse(body, GroupedStyles, culture, out var number) || !double.IsFinite(number)) return null;
        var decimals = body.Contains(culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal);
        return new RecognizedInput(CellValue.Number(number / 100), (decimals, percent.Leading) switch
        {
            (true, true) => "%0.00",
            (false, true) => "%0",
            (true, false) => "0.00%",
            _ => "0%",
        });
    }

    private RecognizedInput? Currency(string text, CultureInfo culture)
    {
        var (negated, signless) = text switch
        {
            ['(', .. var inner, ')'] => (true, inner.Trim()),
            ['-', .. var inner] => (true, inner.TrimStart()),
            ['+', .. var inner] => (false, inner.TrimStart()),
            _ => (false, text),
        };
        if (!ReferenceEquals(signless, text) && SignedCurrency(signless, culture) is { Value: var value } unsigned)
            return value.AsNumber() < 0 ? null : unsigned with { Value = CellValue.Number(negated ? -value.AsNumber() : value.AsNumber()) };
        return SignedCurrency(text, culture);
    }

    private RecognizedInput? SignedCurrency(string text, CultureInfo culture)
    {
        foreach (var symbol in new[] { culture.NumberFormat.CurrencySymbol, Euro }.Distinct())
        {
            if (symbol.Length == 0) continue;
            string body;
            if (text.StartsWith(symbol, StringComparison.Ordinal)) body = text[symbol.Length..];
            else if (text.EndsWith(symbol, StringComparison.Ordinal)) body = text[..^symbol.Length];
            else continue;

            if (!double.TryParse(body.Trim(), GroupedStyles, culture, out var number) || !double.IsFinite(number)) continue;
            return new RecognizedInput(CellValue.Number(number), symbol == Euro && symbol != culture.NumberFormat.CurrencySymbol ? EuroFormat : CurrencyCode(symbol, culture.NumberFormat.CurrencyPositivePattern));
        }
        return null;
    }

    private static string CurrencyCode(string symbol, int pattern) => pattern switch
    {
        0 => $"\"{symbol}\"#,##0.00",
        1 => $"#,##0.00\"{symbol}\"",
        2 => $"\"{symbol}\" #,##0.00",
        _ => $"#,##0.00 \"{symbol}\"",
    };

    private RecognizedInput? DayMonth(string text, CultureInfo culture)
    {
        foreach (var separator in DayMonthSeparators(culture))
        {
            var parts = (separator == '.' && text.EndsWith('.') ? text[..^1] : text).Split(separator, SpacesDates(culture) ? StringSplitOptions.TrimEntries : StringSplitOptions.None);
            if (parts.Length != 2 || !parts.All(part => part.Length is > 0 and <= 2 && part.All(char.IsAsciiDigit))) continue;
            var first = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var second = int.Parse(parts[1], CultureInfo.InvariantCulture);
            var (day, month) = MonthFirst(culture) ? (second, first) : (first, second);
            var year = clock.GetLocalNow().Year;
            if (month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
            return new RecognizedInput(CellValue.Number((new DateTime(year, month, day) - Epoch).TotalDays), DayMonthFormat(culture)) { AssumesCurrentYear = true };
        }
        return null;
    }

    private static char[] DayMonthSeparators(CultureInfo culture) =>
        culture.DateTimeFormat.DateSeparator.StartsWith('.') ? ['/', '-', '.'] : ['/', '-'];

    private static string DayMonthFormat(CultureInfo culture) => SpreadsheetVocabulary.Shared.For(culture.Name).DayMonth;

    private static string DayMonthYearFormat(CultureInfo culture) => SpreadsheetVocabulary.Shared.For(culture.Name).DayMonthYear;

    private RecognizedInput? NamedDate(string text, CultureInfo culture)
    {
        if (!text.Any(char.IsLetter) || !text.Any(char.IsAsciiDigit)) return null;
        var spaced = text.Replace(",", " ", StringComparison.Ordinal).Replace("  ", " ", StringComparison.Ordinal);
        if (DateTime.TryParseExact(spaced, NamedFullDates, culture, DateTimeStyles.AllowWhiteSpaces, out var full))
            return new RecognizedInput(CellValue.Number((full - Epoch).TotalDays), DayMonthYearFormat(culture));
        var year = clock.GetLocalNow().Year.ToString(CultureInfo.InvariantCulture);
        foreach (var pattern in NamedDayMonths)
        {
            if (DateTime.TryParseExact($"{spaced} {year}", pattern + " yyyy", culture, DateTimeStyles.AllowWhiteSpaces, out var date))
                return new RecognizedInput(CellValue.Number((date - Epoch).TotalDays), DayMonthFormat(culture)) { AssumesCurrentYear = true };
        }
        return null;
    }

    private RecognizedInput? Time(string text)
    {
        if (TimeSpan.TryParseExact(text, TimesWithSeconds, CultureInfo.InvariantCulture, out var withSeconds))
            return new RecognizedInput(CellValue.Number(withSeconds.TotalDays), "hh:mm:ss");
        if (TimeSpan.TryParseExact(text, Times, CultureInfo.InvariantCulture, out var time))
            return new RecognizedInput(CellValue.Number(time.TotalDays), "hh:mm");
        return null;
    }

    private RecognizedInput? Date(string text, CultureInfo culture)
    {
        if (DateTime.TryParseExact(text, IsoDates, CultureInfo.InvariantCulture, DateTimeStyles.None, out var iso))
            return new RecognizedInput(CellValue.Number((iso - Epoch).TotalDays), "yyyy-mm-dd");

        var monthFirst = MonthFirst(culture);
        var yearFirst = YearFirst(culture);
        var spaced = SpacesDates(culture);
        foreach (var separator in new[] { '/', '-', '.' })
        {
            var parts = spaced && separator == '.' ? text.TrimEnd('.').Split(separator, StringSplitOptions.TrimEntries) : text.Split(separator);
            if (parts.Length != 3 || !parts.All(part => part.Length is > 0 and <= 4 && part.All(char.IsAsciiDigit))) continue;
            if (yearFirst && parts[2].Length <= 2) parts = [parts[1], parts[2], parts[0]];
            var first = int.Parse(parts[0], CultureInfo.InvariantCulture);
            var second = int.Parse(parts[1], CultureInfo.InvariantCulture);
            var year = int.Parse(parts[2], CultureInfo.InvariantCulture);
            if (parts[2].Length <= 2) year = culture.DateTimeFormat.Calendar.ToFourDigitYear(year);
            var (day, month) = monthFirst ? (second, first) : (first, second);
            if (year is < 1 or > 9999 || month is < 1 or > 12 || day < 1 || day > DateTime.DaysInMonth(year, month)) return null;
            var value = new DateTime(year, month, day);
            return new RecognizedInput(CellValue.Number((value - Epoch).TotalDays), systemDates.ShortDate(culture));
        }
        return null;
    }

    private RecognizedInput? Moment(string text, CultureInfo culture)
    {
        string[] parts = SpacesDates(culture) && text.LastIndexOf(' ') is > 0 and var gap
            ? [text[..gap].Trim(), text[(gap + 1)..]]
            : text.Split(' ', 2, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length != 2 || Date(parts[0], culture) is not { } day || Time(parts[1]) is not { } time) return null;
        var clock = time.FormatCode == "hh:mm" ? "hh:mm" : "hh:mm:ss";
        var order = day.FormatCode == "yyyy-mm-dd" ? "yyyy-mm-dd" : day.FormatCode;
        return new RecognizedInput(CellValue.Number(day.Value.AsNumber() + time.Value.AsNumber()), $"{order} {clock}");
    }

    private static bool YearFirst(CultureInfo culture) => culture.DateTimeFormat.ShortDatePattern.TrimStart() is ['y', ..];

    private static bool SpacesDates(CultureInfo culture) => culture.DateTimeFormat.DateSeparator is ". ";

    private bool MonthFirst(CultureInfo culture)
    {
        var pattern = culture.DateTimeFormat.ShortDatePattern;
        var month = pattern.IndexOf('M', StringComparison.Ordinal);
        var day = pattern.IndexOf('d', StringComparison.Ordinal);
        return month >= 0 && day >= 0 && month < day;
    }
}
