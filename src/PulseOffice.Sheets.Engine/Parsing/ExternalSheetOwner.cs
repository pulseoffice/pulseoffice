using System.Text.RegularExpressions;

namespace PulseOffice.Sheets.Engine.Parsing;

public sealed class ExternalSheetOwner
{
    private static readonly Regex FileName = new(@"\.[A-Za-z][A-Za-z0-9]{2,4}$", RegexOptions.CultureInvariant | RegexOptions.Compiled, TimeSpan.FromSeconds(1));

    public bool Holds(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return owner.Length > 2 && owner[0] == '[' && owner.IndexOf(']', StringComparison.Ordinal) > 1;
    }

    public string Bracketed(string owner)
    {
        ArgumentNullException.ThrowIfNull(owner);
        return !Holds(owner) && FileName.IsMatch(owner) ? $"[{owner}]" : owner;
    }

    public string BookFirst(string quoted)
    {
        ArgumentNullException.ThrowIfNull(quoted);
        var open = quoted.IndexOf('[', StringComparison.Ordinal);
        var close = quoted.IndexOf(']', StringComparison.Ordinal);
        if (open <= 0 || close < open + 2) return quoted;
        return $"[{quoted[..open]}{quoted[(open + 1)..close]}]{quoted[(close + 1)..]}";
    }
}
