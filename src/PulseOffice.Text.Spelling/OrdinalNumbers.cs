namespace PulseOffice.Text.Spelling;

internal static class OrdinalNumbers
{
    private static readonly HashSet<string> WrittenWithDot = new(StringComparer.Ordinal)
    {
        "bs", "cs", "da", "de", "et", "eu", "fi", "fo", "hr", "hu", "is", "lb", "lv", "nb", "nn", "no", "pl", "sk", "sl", "sr", "tr",
    };

    public static bool EndsAt(char before, char mark, string language) =>
        mark == '.' && char.IsDigit(before) && WrittenWithDot.Contains(language);
}
