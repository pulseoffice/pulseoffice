using System.Globalization;

namespace PulseOffice.Foundation.Text;

public interface ILanguageCultures
{
    CultureInfo Of(string? language);

    bool DistinguishesDottedI(string? language);
}

public sealed class LanguageCultures : ILanguageCultures
{
    private const char DottedCapital = '\u0130';

    public CultureInfo Of(string? language) => Known(language) ?? CultureInfo.CurrentCulture;

    public bool DistinguishesDottedI(string? language) => Known(language) is { } culture && culture.TextInfo.ToUpper('i') == DottedCapital;

    private static CultureInfo? Known(string? language)
    {
        if (string.IsNullOrWhiteSpace(language)) return null;
        try
        {
            return CultureInfo.GetCultureInfo(language.Trim().Replace('_', '-'));
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
    }
}
