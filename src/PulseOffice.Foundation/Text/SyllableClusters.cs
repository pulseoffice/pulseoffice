using System.Globalization;

namespace PulseOffice.Foundation.Text;

public enum UnspacedScript
{
    None,
    Thai,
    Lao,
    Khmer,
    Burmese,
}

public interface ISyllableClusters
{
    UnspacedScript ScriptOf(char letter);

    bool Splits(string text, int index);

    int WholeEnd(string text, int start, int end);
}

public sealed class SyllableClusters : ISyllableClusters
{
    private const string CannotStart = "ะาำๅๆฯະາຳຽໆຯ។៕៖ៗ៘៚၊။";
    private const string CannotEnd = "เแโใไເແໂໃໄ\u17D2\u1039";
    private const string AwaitsFinal = "\u0E31\u0E37\u0E47\u0EB1\u0EBB";
    private const string ToneMarks = "\u0E48\u0E49\u0E4A\u0E4B\u0EC8\u0EC9\u0ECA\u0ECB";
    private const char ThaiShortener = '\u0E47';
    private const char ThaiKo = 'ก';
    private const char ThaiSilencer = '\u0E4C';
    private const char BurmeseAsat = '\u103A';
    private const char BurmeseVirama = '\u1039';
    private const char BurmeseDot = '\u1037';
    private const char Joiner = '\u200D';

    public UnspacedScript ScriptOf(char letter) => letter switch
    {
        >= '\u0E01' and <= '\u0E5B' => UnspacedScript.Thai,
        >= '\u0E81' and <= '\u0EDF' => UnspacedScript.Lao,
        >= '\u1780' and <= '\u17F9' => UnspacedScript.Khmer,
        >= '\u1000' and <= '\u109F' or >= '\uA9E0' and <= '\uA9FE' or >= '\uAA60' and <= '\uAA7F' => UnspacedScript.Burmese,
        _ => UnspacedScript.None,
    };

    public bool Splits(string text, int index)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (index <= 0 || index >= text.Length) return false;
        var (before, after) = (text[index - 1], text[index]);
        if (char.IsLowSurrogate(after) && char.IsHighSurrogate(before)) return true;
        if (IsMark(after) || after == Joiner || before == Joiner) return !char.IsWhiteSpace(before);
        if (CannotStart.Contains(after)) return !char.IsWhiteSpace(before);
        if (CannotEnd.Contains(before)) return !char.IsWhiteSpace(after);
        var script = ScriptOf(before);
        if (script == UnspacedScript.None || script != ScriptOf(after)) return false;
        if (char.IsDigit(before) && char.IsDigit(after)) return true;
        return script switch
        {
            UnspacedScript.Thai => AwaitsFinalAt(text, index) || IsSilenced(text, index),
            UnspacedScript.Lao => AwaitsFinalAt(text, index),
            UnspacedScript.Burmese => IsFinal(text, index),
            _ => false,
        };
    }

    public int WholeEnd(string text, int start, int end)
    {
        ArgumentNullException.ThrowIfNull(text);
        var whole = end;
        while (whole > start && Splits(text, whole)) whole--;
        if (whole > start) return whole;
        whole = Math.Max(start + 1, end);
        while (whole < text.Length && Splits(text, whole)) whole++;
        return whole;
    }

    private static bool AwaitsFinalAt(string text, int index)
    {
        var last = index - 1;
        while (last > 0 && ToneMarks.Contains(text[last])) last--;
        if (!AwaitsFinal.Contains(text[last])) return false;
        return text[last] != ThaiShortener || last == 0 || text[last - 1] != ThaiKo || last > 1 && CannotEnd.Contains(text[last - 2]);
    }

    private static bool IsSilenced(string text, int index)
    {
        var next = index + 1;
        if (next < text.Length && text[next] is '\u0E34' or '\u0E38') next++;
        return next < text.Length && text[next] == ThaiSilencer;
    }

    private static bool IsFinal(string text, int index)
    {
        var next = index + 1;
        if (next < text.Length && text[next] == BurmeseDot) next++;
        return next < text.Length && text[next] is BurmeseAsat or BurmeseVirama;
    }

    private static bool IsMark(char letter) =>
        char.GetUnicodeCategory(letter) is UnicodeCategory.NonSpacingMark or UnicodeCategory.SpacingCombiningMark or UnicodeCategory.EnclosingMark;
}
