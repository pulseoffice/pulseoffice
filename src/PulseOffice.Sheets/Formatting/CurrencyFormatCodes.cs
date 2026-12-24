using System.Globalization;
using System.Text.RegularExpressions;

namespace PulseOffice.Sheets.Formatting;

public interface ICurrencyFormatCodes
{
    string Quoted(string code);

    string Bracketed(string code);
}

public sealed partial class CurrencyFormatCodes : ICurrencyFormatCodes
{
    private const int LongestSymbol = 4;

    private static readonly HashSet<string> NamedSymbols = new(StringComparer.Ordinal)
    {
        "CHF", "EUR", "USD", "GBP", "JPY", "CNY", "CAD", "AUD", "INR", "BRL", "SEK", "NOK", "DKK", "PLN", "CZK", "HUF", "RON",
        "kr", "kr.", "zł", "Kč", "Ft", "lei", "Fr.",
    };

    public string Quoted(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        var plain = EscapedSpace().Replace(BracketedSymbol().Replace(code, match => $"\"{match.Groups["symbol"].Value}\""), " ");
        return QuotedText().Replace(plain, match => Placed(match, symbol => $"\"{symbol}\""));
    }

    public string Bracketed(string code)
    {
        ArgumentNullException.ThrowIfNull(code);
        return QuotedText().Replace(code, match => Placed(match, symbol => $"[${symbol}]"));
    }

    private static string Placed(Match match, Func<string, string> written)
    {
        var text = match.Groups["text"].Value;
        var symbol = text.Trim();
        if (!IsSymbol(symbol)) return match.Value;
        var start = text.IndexOf(symbol, StringComparison.Ordinal);
        return text[..start] + written(symbol) + text[(start + symbol.Length)..];
    }

    private static bool IsSymbol(string text) =>
        NamedSymbols.Contains(text)
        || text.Length is > 0 and <= LongestSymbol
            && text.Any(character => char.GetUnicodeCategory(character) == UnicodeCategory.CurrencySymbol)
            && text.All(character => char.IsLetter(character) || char.GetUnicodeCategory(character) == UnicodeCategory.CurrencySymbol);

    [GeneratedRegex("\"(?<text>[^\"]*)\"")]
    private static partial Regex QuotedText();

    [GeneratedRegex(@"\[\$(?<symbol>[^\]\-""]+)(?:-[0-9A-Fa-f]+)?\]")]
    private static partial Regex BracketedSymbol();

    [GeneratedRegex(@"\\ ")]
    private static partial Regex EscapedSpace();
}
