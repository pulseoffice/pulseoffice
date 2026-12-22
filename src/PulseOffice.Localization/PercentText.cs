using System.Globalization;

namespace PulseOffice.Localization;

public static class PercentText
{
    public static string Of(double percent, CultureInfo culture) =>
        (Math.Round(percent) / 100).ToString("P0", culture);
}
