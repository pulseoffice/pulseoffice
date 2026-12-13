using System.Globalization;

namespace PulseOffice.Document.Metadata;

public interface ICustomPropertyValueText
{
    string Display(CustomPropertyKind kind, string stored, CultureInfo culture);

    bool TryStore(CustomPropertyKind kind, string typed, CultureInfo culture, out string stored);
}

public sealed class CustomPropertyValueText : ICustomPropertyValueText
{
    private readonly string[] _isoForms = ["yyyy-MM-dd", "yyyy-MM-ddTHH:mm:ss", "yyyy-MM-ddTHH:mm:ssZ", "yyyy-MM-ddTHH:mm:ss.FFFFFFF", "yyyy-MM-ddTHH:mm:ss.FFFFFFFZ", "yyyy-MM-ddTHH:mm:sszzz"];

    public string Display(CustomPropertyKind kind, string stored, CultureInfo culture) => kind switch
    {
        CustomPropertyKind.Date when TryIso(stored, out var moment) => moment.TimeOfDay == TimeSpan.Zero
            ? moment.ToString("d", culture)
            : moment.ToString("g", culture),
        CustomPropertyKind.Number when double.TryParse(stored, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) => number.ToString("G15", culture),
        _ => stored,
    };

    public bool TryStore(CustomPropertyKind kind, string typed, CultureInfo culture, out string stored)
    {
        var text = typed.Trim();
        switch (kind)
        {
            case CustomPropertyKind.Date:
                if (TryIso(text, out var iso) || DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out iso))
                {
                    stored = iso.TimeOfDay == TimeSpan.Zero
                        ? iso.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)
                        : iso.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture);
                    return true;
                }

                break;
            case CustomPropertyKind.Number:
                if (double.TryParse(text, NumberStyles.Float, culture, out var number)
                    || double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out number))
                {
                    stored = number.ToString("R", CultureInfo.InvariantCulture);
                    return true;
                }

                break;
            case CustomPropertyKind.Boolean:
                if (bool.TryParse(text, out var flag))
                {
                    stored = flag ? "true" : "false";
                    return true;
                }

                break;
            default:
                stored = typed;
                return true;
        }

        stored = typed;
        return false;
    }

    public bool TryIso(string text, out DateTime moment) =>
        DateTime.TryParseExact(text, _isoForms, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out moment);
}
