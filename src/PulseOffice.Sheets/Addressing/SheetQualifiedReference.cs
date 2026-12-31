using System.Text.RegularExpressions;

namespace PulseOffice.Sheets.Addressing;

public sealed record SheetQualifiedReference(string? Sheet, string Local);

public sealed partial class SheetReferenceText
{
    public SheetQualifiedReference Split(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var trimmed = text.Trim();
        var separator = Separator(trimmed);
        var local = Local(trimmed[(separator + 1)..]);
        if (separator <= 0) return new SheetQualifiedReference(null, local);
        var sheet = trimmed[..separator].Trim().TrimStart('$');
        if (sheet.Length >= 2 && sheet[0] == '\'' && sheet[^1] == '\'')
            sheet = sheet[1..^1].Replace("''", "'", StringComparison.Ordinal);
        return new SheetQualifiedReference(sheet.Length == 0 ? null : sheet, local);
    }

    public string DisplayedLink(string link)
    {
        ArgumentNullException.ThrowIfNull(link);
        return link.StartsWith('#') && Split(link[1..]) is { Sheet: { } sheet } reference && IsAddress(reference.Local)
            ? "#" + Join(sheet, reference.Local)
            : link;
    }

    public string Displayed(string references)
    {
        ArgumentNullException.ThrowIfNull(references);
        return QuotedSheet().Replace(references, match => NameLetters.IsPlain(match.Groups["name"].Value) ? match.Groups["name"].Value + "!" : match.Value);
    }

    public string Stored(string reference)
    {
        ArgumentNullException.ThrowIfNull(reference);
        return !reference.TrimStart(' ', '$', '=').StartsWith('\'') && Split(reference) is { Sheet: { } sheet } split && IsAddress(split.Local) && Quoted(sheet) != sheet
            ? Join(sheet, split.Local)
            : reference;
    }

    [GeneratedRegex("(?<=^|,)'(?<name>[^']+)'!")]
    private static partial Regex QuotedSheet();

    private int Separator(string text)
    {
        var quoted = false;
        var dot = -1;
        for (var index = 0; index < text.Length; index++)
        {
            if (text[index] == '\'') quoted = !quoted;
            else if (quoted) continue;
            else if (text[index] == '!') return index;
            else if (text[index] == '.' && !text[..index].Contains(':', StringComparison.Ordinal)) dot = index;
        }
        return dot > 0 && IsAddress(Local(text[(dot + 1)..])) ? dot : -1;
    }

    private string Local(string text)
    {
        var plain = text.Replace("$", string.Empty, StringComparison.Ordinal).Trim();
        var colon = plain.IndexOf(':', StringComparison.Ordinal);
        if (colon < 0) return plain;
        var second = plain[(colon + 1)..];
        var qualified = second.LastIndexOfAny(['!', '.']);
        return qualified > 0 && IsAddress(second[(qualified + 1)..]) ? plain[..(colon + 1)] + second[(qualified + 1)..] : plain;
    }

    private bool IsAddress(string local) =>
        CellRange.TryParseA1(local, out _)
        || local.Split(':') is { Length: 2 } ends && (ends.All(end => end.Length is > 0 and <= 3 && end.All(char.IsAsciiLetter)) || ends.All(end => end.Length > 0 && end.All(char.IsAsciiDigit)));

    public string Join(string? sheet, string local) =>
        string.IsNullOrEmpty(sheet) ? local : $"{Quoted(sheet)}!{local}";

    public string? Qualify(string? sheet, string? ownSheet, string? local)
    {
        if (string.IsNullOrWhiteSpace(local)) return null;
        return string.IsNullOrEmpty(sheet) || string.Equals(sheet, ownSheet, StringComparison.OrdinalIgnoreCase) ? local : Join(sheet, local);
    }

    private string Quoted(string sheet) =>
        sheet.All(c => char.IsLetterOrDigit(c) || c == '_') && !char.IsDigit(sheet[0])
            ? sheet
            : $"'{sheet.Replace("'", "''", StringComparison.Ordinal)}'";
}
