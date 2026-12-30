using System.Globalization;

namespace PulseOffice.Sheets.Addressing;

public static class NameLetters
{
    private const char ZeroWidthNonJoiner = '\u200C';
    private const char ZeroWidthJoiner = '\u200D';

    public static bool Holds(char character) =>
        char.IsLetterOrDigit(character) || character is ZeroWidthNonJoiner or ZeroWidthJoiner
        || char.GetUnicodeCategory(character) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark;

    public static bool IsPlain(string name)
    {
        ArgumentNullException.ThrowIfNull(name);
        return name.Length > 0 && (char.IsLetter(name[0]) || name[0] == '_') && name.All(character => Holds(character) || character == '_');
    }
}
