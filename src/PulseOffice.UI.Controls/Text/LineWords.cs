namespace PulseOffice.UI.Controls.Text;

public static class LineWords
{
    public static IEnumerable<string> Of(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var start = 0;
        for (var index = 0; index < text.Length; index++)
        {
            if (char.IsWhiteSpace(text[index]))
            {
                if (index > start) yield return text[start..index];
                start = index + 1;
            }
            else if (index > start && BreaksAround(text[index]) && BreaksAround(text[index - 1]) && char.IsLetterOrDigit(text[index]))
            {
                yield return text[start..index];
                start = index;
            }
        }

        if (start < text.Length) yield return text[start..];
    }

    public static bool KeepsKoreanWords(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return text.Any(IsHangul) && text.Contains(' ', StringComparison.Ordinal);
    }

    public static bool SplitsKoreanWord(char before, char after) =>
        !char.IsWhiteSpace(before) && !char.IsWhiteSpace(after) && (IsHangul(before) && (IsHangul(after) || char.IsPunctuation(after)) || IsHangul(after) && char.IsLetterOrDigit(before));

    private static bool IsHangul(char character) => character is >= '\uAC00' and <= '\uD7A3';

    private static bool BreaksAround(char character) => character is >= '\u2E80' and <= '\u9FFF' or >= '\uF900' and <= '\uFAFF' or >= '\uFF00' and <= '\uFFEF';
}
