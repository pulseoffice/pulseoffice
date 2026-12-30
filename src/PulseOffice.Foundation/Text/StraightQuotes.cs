namespace PulseOffice.Foundation.Text;

public interface IStraightQuotes
{
    string Comparable(string text, string wanted);
}

public sealed class StraightQuotes : IStraightQuotes
{
    private const string SingleMarks = "\u2018\u2019\u201A\u2039\u203A";
    private const string DoubleMarks = "\u201C\u201D\u201E\u00AB\u00BB\u300C\u300D";

    public string Comparable(string text, string wanted)
    {
        ArgumentNullException.ThrowIfNull(text);
        ArgumentNullException.ThrowIfNull(wanted);
        var (single, both) = (wanted.Contains('\'', StringComparison.Ordinal), wanted.Contains('"', StringComparison.Ordinal));
        if (!(single && text.AsSpan().IndexOfAny(SingleMarks) >= 0) && !(both && text.AsSpan().IndexOfAny(DoubleMarks) >= 0)) return text;
        return string.Create(text.Length, (text, single, both), static (written, source) =>
        {
            for (var index = 0; index < written.Length; index++)
            {
                var letter = source.text[index];
                written[index] = source.single && SingleMarks.Contains(letter) ? '\'' : source.both && DoubleMarks.Contains(letter) ? '"' : letter;
            }
        });
    }
}
