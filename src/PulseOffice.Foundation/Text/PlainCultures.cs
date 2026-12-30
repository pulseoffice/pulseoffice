using System.Collections.Concurrent;
using System.Globalization;

namespace PulseOffice.Foundation.Text;

public interface IPlainCultures
{
    CultureInfo Of(CultureInfo culture);
}

public sealed class PlainCultures : IPlainCultures
{
    private const string Minus = "-";
    private const string Plus = "+";
    private const string PercentSign = "%";
    private const string IndianShortDate = "d/M/yyyy";

    private readonly ConcurrentDictionary<CultureInfo, CultureInfo> _known = new(ReferenceEqualityComparer.Instance);

    public CultureInfo Of(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return _known.GetOrAdd(culture, Plain);
    }

    private static CultureInfo Plain(CultureInfo culture)
    {
        if (HasPlainNumbers(culture.NumberFormat) && HasPlainDates(culture.DateTimeFormat) && !GroupsCurrencyApart(culture.NumberFormat) && !WritesIndianMonthFirst(culture)) return culture;
        var plain = (CultureInfo)culture.Clone();
        if (!HasPlainNumbers(culture.NumberFormat)) SetNumbers(plain.NumberFormat);
        if (!HasPlainDates(culture.DateTimeFormat)) SetDates(plain);
        if (GroupsCurrencyApart(culture.NumberFormat)) plain.NumberFormat.CurrencyGroupSizes = culture.NumberFormat.NumberGroupSizes;
        if (WritesIndianMonthFirst(culture)) plain.DateTimeFormat.ShortDatePattern = IndianShortDate;
        return CultureInfo.ReadOnly(plain);
    }

    private static bool GroupsCurrencyApart(NumberFormatInfo numbers) =>
        numbers.NumberGroupSizes is [3, 2] && !numbers.CurrencyGroupSizes.SequenceEqual(numbers.NumberGroupSizes);

    private static bool WritesIndianMonthFirst(CultureInfo culture) =>
        culture.Name.EndsWith("-IN", StringComparison.OrdinalIgnoreCase) && culture.DateTimeFormat.ShortDatePattern.StartsWith('M');

    private static bool HasPlainNumbers(NumberFormatInfo numbers) =>
        numbers.NegativeSign == Minus && numbers.PositiveSign == Plus && numbers.PercentSymbol == PercentSign
        && IsPlainSeparator(numbers.NumberDecimalSeparator) && IsPlainSeparator(numbers.CurrencyDecimalSeparator) && IsPlainSeparator(numbers.PercentDecimalSeparator);

    private static bool IsPlainSeparator(string separator) => separator is "." or ",";

    private static void SetNumbers(NumberFormatInfo numbers)
    {
        numbers.NegativeSign = Minus;
        numbers.PositiveSign = Plus;
        numbers.PercentSymbol = PercentSign;
        if (!IsPlainSeparator(numbers.NumberDecimalSeparator)) (numbers.NumberDecimalSeparator, numbers.NumberGroupSeparator) = (".", ",");
        if (!IsPlainSeparator(numbers.CurrencyDecimalSeparator)) (numbers.CurrencyDecimalSeparator, numbers.CurrencyGroupSeparator) = (".", ",");
        if (!IsPlainSeparator(numbers.PercentDecimalSeparator)) (numbers.PercentDecimalSeparator, numbers.PercentGroupSeparator) = (".", ",");
        numbers.CurrencySymbol = WithoutMarks(numbers.CurrencySymbol);
    }

    private static bool HasPlainDates(DateTimeFormatInfo dates) =>
        dates.Calendar is GregorianCalendar && !HasMarks(dates.ShortDatePattern) && !HasMarks(dates.DateSeparator) && !HasMarks(dates.LongDatePattern);

    private static void SetDates(CultureInfo culture)
    {
        if (culture.DateTimeFormat.Calendar is not GregorianCalendar && culture.OptionalCalendars.OfType<GregorianCalendar>().FirstOrDefault() is { } gregorian)
            culture.DateTimeFormat.Calendar = gregorian;
        var dates = culture.DateTimeFormat;
        var (shortDate, longDate) = (WithoutMarks(dates.ShortDatePattern), WithoutMarks(dates.LongDatePattern));
        dates.DateSeparator = WithoutMarks(dates.DateSeparator);
        dates.ShortDatePattern = shortDate;
        dates.LongDatePattern = longDate;
    }

    private static bool IsMark(char character) => character is '\u200e' or '\u200f' or '\u061c';

    private static bool HasMarks(string text) => text.Any(IsMark);

    private static string WithoutMarks(string text) => string.Concat(text.Where(character => !IsMark(character)));
}
