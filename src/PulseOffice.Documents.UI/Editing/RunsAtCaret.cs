using PulseOffice.Text.Rich;

namespace PulseOffice.Documents.UI.Editing;

public sealed class RunsAtCaret
{
    public TextRun Before(TextParagraph content, int offset)
    {
        ArgumentNullException.ThrowIfNull(content);
        IReadOnlyList<TextRun> runs = content.Runs.Count == 0 ? [new TextRun(content.Text)] : content.Runs;
        var end = 0;
        foreach (var run in runs)
        {
            end += run.Text.Length;
            if (offset <= end) return run;
        }
        return runs[^1];
    }
}
