using System.Globalization;

namespace PulseOffice.Localization;

public static class PercentText
{
    public static string Of(double percent, CultureInfo culture) =>
        (Math.Round(percent) / 100).ToString("P0", culture);

    public static string Around(string number, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return 0.ToString("P0", culture).Replace("0", number, StringComparison.Ordinal);
    }
}
