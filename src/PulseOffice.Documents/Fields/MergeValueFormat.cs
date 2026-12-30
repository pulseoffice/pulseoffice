using System.Globalization;
using System.Text;
using PulseOffice.Foundation.Text;
using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.Fields;

public static class MergeCases
{
    public const string Upper = "upper";
    public const string Lower = "lower";
    public const string Caps = "caps";
    public const string FirstCap = "firstcap";

    public static readonly IReadOnlyList<string> All = [Upper, Lower, Caps, FirstCap];
}

public interface IMergeValueFormat
{
    string Shown(string? value, FieldDetail? detail, CultureInfo culture);
}

public sealed class MergeValueFormat(IWordNumberPictures numbers, IDocumentCapitals capitals) : IMergeValueFormat
{
    public MergeValueFormat(IWordNumberPictures numbers) : this(numbers, new DocumentCapitals())
    {
    }

    private readonly DigitGrouping _grouping = new();

    public string Shown(string? value, FieldDetail? detail, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        if (string.IsNullOrEmpty(value)) return string.Empty;
        var shaped = Cased(Dated(Numbered(value, detail?.Value, culture), detail?.DatePicture, culture), detail?.Format, culture);
        return (detail?.WhenTrue ?? string.Empty) + shaped + (detail?.WhenFalse ?? string.Empty);
    }

    private string Dated(string value, string? picture, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(picture)) return value;
        if (!DateTime.TryParse(value, culture, DateTimeStyles.None, out var date) && !DateTime.TryParse(value, CultureInfo.InvariantCulture, DateTimeStyles.None, out date))
            return value;
        try
        {
            return date.ToString(picture, culture);
        }
        catch (FormatException)
        {
            return value;
        }
    }

    private string Numbered(string value, string? picture, CultureInfo culture)
    {
        if (string.IsNullOrEmpty(picture)) return value;
        return Parsed(value, culture) is { } number ? numbers.Format(number, picture, culture) : value;
    }

    private decimal? Parsed(string value, CultureInfo culture)
    {
        const NumberStyles plain = NumberStyles.Number & ~NumberStyles.AllowThousands;
        if (decimal.TryParse(value, plain, culture, out var number)) return number;
        if (GroupedWell(value, culture) && decimal.TryParse(value, NumberStyles.Number, culture, out number)) return number;
        return decimal.TryParse(value, NumberStyles.Number, CultureInfo.InvariantCulture, out number) ? number : null;
    }

    private bool GroupedWell(string value, CultureInfo culture)
    {
        var whole = value.Trim().Split(culture.NumberFormat.NumberDecimalSeparator)[0].TrimStart('-', '+');
        var groups = whole.Split(culture.NumberFormat.NumberGroupSeparator);
        return groups.Length > 1 && _grouping.Accepts(groups, culture);
    }

    private string Cased(string value, string? casing, CultureInfo culture) => casing switch
    {
        MergeCases.Upper => capitals.Capitals(value, culture),
        MergeCases.Lower => value.ToLower(culture),
        MergeCases.Caps => Words(value, culture),
        MergeCases.FirstCap => capitals.Initial(value, culture),
        _ => value,
    };

    private string Words(string value, CultureInfo culture)
    {
        var builder = new StringBuilder(value.Length);
        var start = true;
        foreach (var character in value)
        {
            builder.Append(start ? capitals.Initial(character.ToString(), culture) : character.ToString());
            start = char.IsWhiteSpace(character) || character == '-';
        }
        return builder.ToString();
    }
}
