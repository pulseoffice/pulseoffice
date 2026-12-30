using System.Globalization;

namespace PulseOffice.Foundation.Text;

public interface IDigitGrouping
{
    bool Accepts(IReadOnlyList<string> groups, CultureInfo culture);
}

public sealed class DigitGrouping : IDigitGrouping
{
    private const int Thousand = 3;
    private const int Lakh = 2;
    private const string IndianRegion = "-IN";

    public bool Accepts(IReadOnlyList<string> groups, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(groups);
        ArgumentNullException.ThrowIfNull(culture);
        if (groups.Count == 0 || groups[0].Length is < 1 or > Thousand || !groups.All(group => group.All(char.IsAsciiDigit))) return false;
        if (groups.Skip(1).All(group => group.Length == Thousand)) return true;
        return WritesLakhs(culture) && groups[0].Length <= Lakh && groups[^1].Length == Thousand
            && groups.Skip(1).SkipLast(1).All(group => group.Length == Lakh);
    }

    private bool WritesLakhs(CultureInfo culture) =>
        culture.NumberFormat.NumberGroupSizes is [Thousand, Lakh] || culture.Name.EndsWith(IndianRegion, StringComparison.OrdinalIgnoreCase);
}
