using PulseOffice.Localization;
using PulseOffice.Sheets.Engine.Localization;
using PulseOffice.Sheets.Engine.Parsing;

namespace PulseOffice.Sheets.UI;

public interface ILocalFormulas
{
    string Canonical(string typed);

    string Shown(string canonical);

    bool Parses(string typed);
}

public sealed class LocalFormulas(IFormulaLocalization localization, IFormulaExpressionParser parser, ITextCatalog texts) : ILocalFormulas
{
    public string Canonical(string typed) =>
        Convert(typed, written => localization.ToCanonical(written, texts.Language.ToCode()));

    public string Shown(string canonical) =>
        Convert(canonical, written => localization.ToDisplay(written, texts.Language.ToCode()));

    public bool Parses(string typed)
    {
        var canonical = Canonical(typed ?? string.Empty);
        if (canonical.Length == 0) return false;
        try
        {
            parser.Parse(canonical.StartsWith('=') ? canonical : "=" + canonical);
            return true;
        }
        catch (FormulaSyntaxException)
        {
            return false;
        }
    }

    private string Convert(string text, Func<string, string> convert)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        if (trimmed.Length == 0) return trimmed;
        var marked = trimmed.StartsWith('=');
        var converted = convert(marked ? trimmed : "=" + trimmed);
        return marked || !converted.StartsWith('=') ? converted : converted[1..];
    }
}
