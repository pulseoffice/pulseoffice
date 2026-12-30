using PulseOffice.Foundation.Text;

namespace PulseOffice.Sheets.Formatting;

public interface IPercentFormatCodes
{
    string Of(bool leading, int decimals);

    string Of(System.Globalization.CultureInfo culture, int decimals);
}

public sealed class PercentFormatCodes : IPercentFormatCodes
{
    private readonly PercentNotation _notation = new();

    public string Of(bool leading, int decimals)
    {
        var number = decimals > 0 ? "0." + new string('0', decimals) : "0";
        return leading ? "%" + number : number + "%";
    }

    public string Of(System.Globalization.CultureInfo culture, int decimals) => Of(_notation.Leads(culture), decimals);
}
