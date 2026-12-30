using System.Globalization;
using System.Text.RegularExpressions;
using System.Xml.Linq;
using static PulseOffice.Formats.Packaging.OdfPackage;

namespace PulseOffice.Formats.Odf;

internal sealed partial class NumberFormatLocale(TextCodecs.IOdfLanguageAttributes languages)
{
    public NumberFormatLocale() : this(new TextCodecs.OdfLanguageAttributes())
    {
    }

    public string Strip(string code) => LocaleTag().Replace(code, string.Empty);

    public void Apply(string section, XElement style)
    {
        var match = LocaleTag().Match(section);
        if (!match.Success || !int.TryParse(match.Groups["lcid"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var lcid) || lcid <= 0) return;
        CultureInfo culture;
        try
        {
            culture = CultureInfo.GetCultureInfo(lcid);
        }
        catch (CultureNotFoundException)
        {
            return;
        }
        foreach (var attribute in languages.Write(culture.Name, TextCodecs.OdfLanguageNames.Number, statesNoCountry: false))
            style.SetAttributeValue(attribute.Name, attribute.Value);
    }

    public string Tag(XElement style)
    {
        if (languages.Read(style, TextCodecs.OdfLanguageNames.Number) is not { } language) return string.Empty;
        try
        {
            var lcid = CultureInfo.GetCultureInfo(language).LCID;
            return lcid is > 0 and not 4096 ? "[$-" + lcid.ToString("X", CultureInfo.InvariantCulture) + "]" : string.Empty;
        }
        catch (CultureNotFoundException)
        {
            return string.Empty;
        }
    }

    [GeneratedRegex(@"\[\$-(?<lcid>[0-9A-Fa-f]{1,8})\]", RegexOptions.CultureInvariant)]
    private static partial Regex LocaleTag();
}
