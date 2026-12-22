using System.Globalization;
using System.Text;

namespace PulseOffice.Sheets.Formatting;

public interface ILocalFormatCode
{
    string Shown(string canonical);

    string Canonical(string shown);
}

public interface ILocalFormatSeparators
{
    string Shown(string canonical);

    string Canonical(string shown);
}

public sealed class LocalFormatCode(ISpreadsheetLocale locale, FormatCodeVocabulary vocabulary, ILocalFormatSeparators separators) : ILocalFormatCode
{
    private const string GeneralName = "General";
    private const string LocalGeneralName = "Standard";

    private static readonly HashSet<string> StandardLanguages = ["it", "de", "fr"];

    public LocalFormatCode(ISpreadsheetLocale locale, FormatCodeVocabulary vocabulary) : this(locale, vocabulary, new LocalFormatSeparators(locale)) { }

    private string Language => locale.Culture.TwoLetterISOLanguageName;

    public string Shown(string canonical)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        if (StandardLanguages.Contains(Language) && string.Equals(canonical.Trim(), GeneralName, StringComparison.OrdinalIgnoreCase)) return LocalGeneralName;
        return vocabulary.ToLanguage(separators.Shown(canonical), Language);
    }

    public string Canonical(string shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        if (string.Equals(shown.Trim(), LocalGeneralName, StringComparison.OrdinalIgnoreCase)) return GeneralName;
        return vocabulary.ToCanonical(separators.Canonical(shown), Language);
    }
}

public sealed class LocalFormatSeparators(ISpreadsheetLocale locale) : ILocalFormatSeparators
{
    private CultureInfo Culture => locale.Culture;

    private bool PointGroups => Culture.NumberFormat.NumberDecimalSeparator == "," && !SpaceGroups;

    private bool SpaceGroups => Culture.NumberFormat.NumberDecimalSeparator == ","
                                && Culture.NumberFormat.NumberGroupSeparator is { Length: 1 } group && char.IsWhiteSpace(group[0]);

    private char Group => Culture.NumberFormat.NumberGroupSeparator[0];

    public string Shown(string canonical)
    {
        ArgumentNullException.ThrowIfNull(canonical);
        return Separate(canonical, (text, run) => run switch
        {
            '.' when PointGroups || SpaceGroups => ",",
            ',' when PointGroups => ".",
            ',' when SpaceGroups => Group.ToString(),
            ' ' when SpaceGroups && !IsFraction(text.Text, text.Index) => "\\ ",
            _ => run.ToString(),
        });
    }

    public string Canonical(string shown)
    {
        ArgumentNullException.ThrowIfNull(shown);
        return Separate(shown, (text, run) => run switch
        {
            ',' when PointGroups || SpaceGroups => ".",
            '.' when PointGroups => ",",
            _ when SpaceGroups && run == Group => ",",
            ' ' when SpaceGroups && !IsFraction(text.Text, text.Index) => ",",
            _ => run.ToString(),
        });
    }

    private string Separate(string code, Func<(string Text, int Index), char, string> replace)
    {
        var result = new StringBuilder(code.Length);
        var quoted = false;
        for (var index = 0; index < code.Length; index++)
        {
            var character = code[index];
            if (character == '\\' && !quoted && index + 1 < code.Length)
            {
                result.Append(character).Append(code[++index]);
                continue;
            }

            if (character == '"') quoted = !quoted;
            if (!quoted && character == '[' && code.IndexOf(']', index) is >= 0 and var closing)
            {
                result.Append(code, index, closing - index + 1);
                index = closing;
                continue;
            }

            if (!quoted && IsSeparator(character) && Separates(code, index)) result.Append(replace((code, index), character));
            else result.Append(character);
        }

        return result.ToString();
    }

    private bool IsSeparator(char character) => character is '.' or ',' or ' ' || SpaceGroups && character == Group;

    private bool Separates(string code, int index) => code[index] == ' '
        ? index > 0 && IsDigit(code[index - 1]) && index + 1 < code.Length && IsDigit(code[index + 1])
        : TouchesDigit(code, index, -1) || TouchesDigit(code, index, 1);

    private bool TouchesDigit(string code, int index, int step)
    {
        var at = index + step;
        while (at >= 0 && at < code.Length && code[at] != ' ' && IsSeparator(code[at])) at += step;
        return at >= 0 && at < code.Length && IsDigit(code[at]);
    }

    private bool IsFraction(string code, int index)
    {
        var at = index + 1;
        while (at < code.Length && IsDigit(code[at])) at++;
        return at < code.Length && code[at] == '/';
    }

    private static bool IsDigit(char character) => character is '0' or '#' or '?';
}
