using System.Globalization;

namespace PulseOffice.UI.Controls.Fields;

public readonly record struct TypedMeasure(string Number, string Unit)
{
    public static TypedMeasure Split(string? text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        var typed = new string([.. (text ?? string.Empty).Where(letter => char.GetUnicodeCategory(letter) != UnicodeCategory.Format)]).Trim();

        var end = typed.Length;
        while (end > 0 && !char.IsDigit(typed[end - 1])) end--;
        if (end == 0) return new TypedMeasure(typed, string.Empty);

        var start = 0;
        while (!StartsNumber(typed, start, culture)) start++;

        var after = typed[end..].Trim();
        var before = typed[..start].Trim();
        return after.Length > 0 && before.Length > 0
            ? new TypedMeasure(typed, string.Empty)
            : new TypedMeasure(typed[start..end], after.Length > 0 ? after : before);
    }

    private static bool StartsNumber(string typed, int index, CultureInfo culture)
    {
        if (char.IsDigit(typed[index])) return true;
        if (index + 1 >= typed.Length) return false;
        var rest = typed.AsSpan(index);
        if (rest.StartsWith(culture.NumberFormat.NegativeSign, StringComparison.Ordinal)
            || rest.StartsWith(culture.NumberFormat.PositiveSign, StringComparison.Ordinal)) return StartsNumber(typed, index + 1, culture);
        return rest.StartsWith(culture.NumberFormat.NumberDecimalSeparator, StringComparison.Ordinal) && char.IsDigit(typed[index + 1]);
    }
}
