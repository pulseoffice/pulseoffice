namespace PulseOffice.Foundation.Languages;

public static class FirstStrongLetter
{
    public static bool IsRightToLeft(string? text)
    {
        foreach (var character in text ?? string.Empty)
        {
            if (IsRightToLeft(character)) return true;
            if (char.IsLetter(character)) return false;
        }
        return false;
    }

    public static bool IsRightToLeft(char character) =>
        character is (>= '\u0590' and <= '\u08FF' and not (>= '\u0660' and <= '\u0669') and not (>= '\u06F0' and <= '\u06F9')) or (>= '\uFB1D' and <= '\uFDFF') or (>= '\uFE70' and <= '\uFEFE');
}
