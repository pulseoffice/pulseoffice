using System.Globalization;

namespace PulseOffice.Foundation.Text;

public sealed record WrittenPercent(string Number, bool Leading);

public interface IPercentNotation
{
    bool Leads(CultureInfo culture);

    WrittenPercent? Read(string text, CultureInfo culture);
}

public sealed class PercentNotation : IPercentNotation
{
    private const int SignBeforeNumber = 2;
    private const int SignAndSpaceBeforeNumber = 3;

    public bool Leads(CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(culture);
        return culture.NumberFormat.PercentPositivePattern is SignBeforeNumber or SignAndSpaceBeforeNumber;
    }

    public WrittenPercent? Read(string text, CultureInfo culture)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        if (trimmed.EndsWith('%')) return new WrittenPercent(trimmed[..^1].TrimEnd(), false);
        if (!Leads(culture)) return null;
        return trimmed switch
        {
            ['%', .. var number] => new WrittenPercent(number.TrimStart(), true),
            ['-' or '+', '%', not ('-' or '+'), ..] => new WrittenPercent(trimmed[0] + trimmed[2..].TrimStart(), true),
            _ => null,
        };
    }
}
