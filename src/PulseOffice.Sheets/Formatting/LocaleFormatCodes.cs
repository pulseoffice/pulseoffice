using System.Globalization;

namespace PulseOffice.Sheets.Formatting;

public interface ILocaleFormatCodes
{
    string ShortDate();

    string DateTime();

    string Currency();

    string Accounting();

    string Percent();
}

public sealed class LocaleFormatCodes(ISpreadsheetLocale locale, ISystemDateCode dates) : ILocaleFormatCodes
{
    private const string NeutralCurrency = "#,##0.00 \"€\"";
    private const string NeutralAccounting = "#,##0.00 \"€\";-#,##0.00 \"€\";\"- €\"";

    public string ShortDate() => dates.ShortDate(locale.Culture);

    public string DateTime() => $"{ShortDate()} hh:mm";

    public string Currency() =>
        Symbol() is { } symbol ? Placed(symbol, "#,##0.00", locale.Culture.NumberFormat.CurrencyPositivePattern) : NeutralCurrency;

    public string Accounting()
    {
        if (Symbol() is not { } symbol) return NeutralAccounting;
        var pattern = locale.Culture.NumberFormat.CurrencyPositivePattern;
        var positive = Placed(symbol, "#,##0.00", pattern);
        return $"{positive};-{positive};{Placed(symbol, "\"-\"", pattern)}";
    }

    public string Percent() => _percents.Of(locale.Culture, decimals: 2);

    private readonly PercentFormatCodes _percents = new();

    private string? Symbol()
    {
        var culture = locale.Culture;
        var symbol = culture.NumberFormat.CurrencySymbol;
        return culture.Equals(CultureInfo.InvariantCulture) || symbol.Length == 0 || symbol == "¤" ? null : symbol;
    }

    private static string Placed(string symbol, string number, int pattern) => pattern switch
    {
        0 => $"\"{symbol}\"{number}",
        1 => $"{number}\"{symbol}\"",
        2 => $"\"{symbol}\" {number}",
        _ => $"{number} \"{symbol}\"",
    };
}
