using PulseOffice.Foundation.Units;
using PulseOffice.Printing;

namespace PulseOffice.Presentations.UI;

public interface IPrintableNotes
{
    bool IsEmpty { get; }

    void Paint(IPageCanvas canvas, DocumentRect area, double fontSize);
}

public sealed class PlainPrintableNotes(string text, ITextWrapper wrapper) : IPrintableNotes
{
    private const double MinimumNotesScale = 0.6;

    public PlainPrintableNotes(string text) : this(text, new TextWrapper())
    {
    }

    public bool IsEmpty => text.Trim().Length == 0;

    public void Paint(IPageCanvas canvas, DocumentRect area, double fontSize)
    {
        ArgumentNullException.ThrowIfNull(canvas);
        var size = fontSize;
        var minimum = fontSize * MinimumNotesScale;
        var (font, lines, lineHeight) = Lines(canvas, area, size);
        while (lines.Count * lineHeight > area.Height.Value && size > minimum)
        {
            size = Math.Max(minimum, size - 0.5);
            (font, lines, lineHeight) = Lines(canvas, area, size);
        }
        var fitting = Math.Max(0, Math.Min(lines.Count, area.Height.Value / Math.Max(1, lineHeight)));
        for (var index = 0; index < fitting; index++)
        {
            var line = index == fitting - 1 && fitting < lines.Count ? lines[index].TrimEnd() + " …" : lines[index];
            canvas.DrawText(line, new DocumentRect(area.Left, new Twip(area.Top.Value + index * lineHeight), area.Width, new Twip(lineHeight)),
                font, PrintColor.Black, PulseOffice.Printing.TextAlignment.Left, PulseOffice.Printing.TextBaseline.Top);
        }
    }

    private (PrintFont Font, IReadOnlyList<string> Lines, int LineHeight) Lines(IPageCanvas canvas, DocumentRect area, double size)
    {
        var font = new PrintFont("Helvetica", size);
        var lines = wrapper.Wrap(text, area.Width, part => canvas.MeasureText(part, font)).ToList();
        return (font, lines, Math.Max(1, Twip.FromPoints(size * 1.25).Value));
    }
}
