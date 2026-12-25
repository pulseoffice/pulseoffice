using System.Text;
using PulseOffice.Foundation.Languages;
using PulseOffice.Sheets.Styling;

namespace PulseOffice.Sheets.Formatting;

public readonly record struct ReadCell(string Text, bool RightToLeft);

public interface ICellReading
{
    ReadCell Read(FormattedCell cell, CellStyle style);
}

public sealed class CellReading : ICellReading
{
    private const char LeftToRightMark = '\u200E';
    private const char RightToLeftMark = '\u200F';

    public ReadCell Read(FormattedCell cell, CellStyle style)
    {
        ArgumentNullException.ThrowIfNull(style);
        var text = cell.Text;
        if (!cell.AlignRight) return new ReadCell(text, style.ReadsRightToLeft(text));
        if (style.Direction == CellTextDirection.RightToLeft) return new ReadCell(text, true);
        return new ReadCell(text.Any(FirstStrongLetter.IsRightToLeft) ? Marked(text) : text, false);
    }

    private string Marked(string text)
    {
        var marked = new StringBuilder(text.Length + 2).Append(LeftToRightMark);
        for (var index = 0; index < text.Length; index++)
        {
            marked.Append(text[index]);
            if (text[index] == '.' && index > 0 && FirstStrongLetter.IsRightToLeft(text[index - 1])
                && (index + 1 == text.Length || !(text[index + 1] == RightToLeftMark || FirstStrongLetter.IsRightToLeft(text[index + 1]))))
                marked.Append(RightToLeftMark);
        }
        return marked.ToString();
    }
}
