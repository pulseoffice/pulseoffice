using System.Text;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.Formatting;

public interface ICellAsianText
{
    string Prepare(string text, CellAsianLayout layout);

    bool Hangs(string text, CellAsianLayout layout);
}

public sealed class CellAsianText : ICellAsianText
{
    private const char WordJoiner = '\u2060';
    private const char SixPerEmSpace = '\u2006';
    private const string NotAtLineStart = "、。，．：；？！）〕］｝〉》」』】〙〗〟’”｠»ゝゞーァィゥェォッャュョヮヵヶぁぃぅぇぉっゃゅょゎゕゖㇰㇱㇲㇳㇴㇵㇶㇷㇸㇹㇺㇻㇼㇽㇾㇿ々〻‐゠–〜？！‼⁇⁈⁉・：；,.!?)]}%";
    private const string NotAtLineEnd = "（〔［｛〈《「『【〘〖〝‘“｟«([{$£¥";
    private const string Hanging = "、。，．";

    public string Prepare(string text, CellAsianLayout layout)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(layout);
        if (text.Length < 2 || !text.Any(IsAsian)) return text;
        if (!layout.ForbiddenRules && !layout.AsianSpacing) return text;

        var built = new StringBuilder(text.Length + 8);
        for (var index = 0; index < text.Length; index++)
        {
            var current = text[index];
            if (index > 0)
            {
                var previous = text[index - 1];
                if (layout.ForbiddenRules && (NotAtLineStart.Contains(current) || NotAtLineEnd.Contains(previous))) built.Append(WordJoiner);
                else if (layout.AsianSpacing && Mixed(previous, current)) built.Append(SixPerEmSpace);
            }
            built.Append(current);
        }
        return built.ToString();
    }

    public bool Hangs(string text, CellAsianLayout layout)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(layout);
        return layout.HangingPunctuation && text.Any(character => Hanging.Contains(character));
    }

    private static bool Mixed(char previous, char current) =>
        (IsAsian(previous) && IsWestern(current)) || (IsWestern(previous) && IsAsian(current));

    private static bool IsWestern(char character) => char.IsAsciiLetterOrDigit(character);

    private static bool IsAsian(char character) =>
        character is (>= '\u3040' and <= '\u30FF') or (>= '\u3400' and <= '\u4DBF') or (>= '\u4E00' and <= '\u9FFF')
            or (>= '\uAC00' and <= '\uD7AF') or (>= '\uF900' and <= '\uFAFF');
}
