using System.Globalization;
using System.Text.RegularExpressions;

namespace PulseOffice.Sheets.Formatting;

public sealed partial class NumberFormatLocaleTag
{
    public CultureInfo? Culture(string section)
    {
        ArgumentNullException.ThrowIfNull(section);
        var match = Tag().Match(section);
        if (!match.Success || !long.TryParse(match.Groups["lcid"].Value, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var tagged)) return null;
        var lcid = (int)(tagged & 0xFFFF);
        if (lcid <= 0) return null;
        try
        {
            var culture = CultureInfo.GetCultureInfo(lcid);
            return culture.Name.Length == 0 ? null : culture;
        }
        catch (CultureNotFoundException)
        {
            return null;
        }
        catch (ArgumentOutOfRangeException)
        {
            return null;
        }
    }

    [GeneratedRegex(@"\[\$[^\]\-]*-(?<lcid>[0-9A-Fa-f]{1,8})\]", RegexOptions.CultureInvariant)]
    private static partial Regex Tag();
}
