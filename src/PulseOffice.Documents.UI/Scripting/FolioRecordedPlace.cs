using PulseOffice.Documents.Blocks;
using PulseOffice.Shell;

namespace PulseOffice.Documents.UI.Scripting;

public sealed class FolioRecordedPlace(IActiveFolioContext context) : IRecordedPlace
{
    public IReadOnlyList<ScriptCallStep> Of(object model)
    {
        if (context.Target?.Editor is not { } editor || !ReferenceEquals(editor.Document, model)) return [];

        var paragraphs = Outside(editor.Document.Body).Select((paragraph, index) => (paragraph.Id, Number: index + 1)).ToDictionary(entry => entry.Id, entry => entry.Number, StringComparer.Ordinal);
        if (!paragraphs.TryGetValue(editor.Caret.ParagraphId, out var number)) return [];
        var (start, end) = editor.Anchor.ParagraphId == editor.Caret.ParagraphId
            ? (Math.Min(editor.Anchor.Offset, editor.Caret.Offset), Math.Max(editor.Anchor.Offset, editor.Caret.Offset))
            : (editor.Caret.Offset, editor.Caret.Offset);
        return [new ScriptCallStep("doc", "Select", [(double)number, (double)start, (double)end])];
    }

    private IEnumerable<ParagraphBlock> Outside(BlockContainer container)
    {
        foreach (var block in container.Blocks)
        {
            if (block is ParagraphBlock paragraph) yield return paragraph;
            else if (block is SectionBlock section)
                foreach (var inner in Outside(section.Content)) yield return inner;
        }
    }
}
