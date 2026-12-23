using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Editing;

namespace PulseOffice.Documents.UI.Commands;

public sealed record FolioCountResult(DocumentStatistics Whole, int Lines);

public interface IFolioWordCount
{
    bool HasNotes(FolioEditor editor);

    FolioCountResult Count(FolioEditor editor, bool withNotes);
}

public sealed class FolioWordCount(IDocumentStatisticsCounter statistics) : IFolioWordCount
{
    public bool HasNotes(FolioEditor editor) => editor.Document.Notes.All.Any();

    public FolioCountResult Count(FolioEditor editor, bool withNotes)
    {
        ArgumentNullException.ThrowIfNull(editor);
        var document = editor.Document;
        var body = editor.Services.Order.StoryOf(document, editor.Services.Stories.Paragraphs(document).First().Id);
        var counted = editor.Services.Controls.Counted.Of(document, body);
        var lines = editor.Layout.Pages.Sum(page => page.Lines.Count);
        if (!withNotes) return new FolioCountResult(statistics.Count(counted), lines);
        var notes = document.Notes.All.SelectMany(note => note.Content.Blocks.OfType<ParagraphBlock>()).ToList();
        var noteLines = editor.Layout.Pages.Sum(page => page.Footnotes?.Lines.Count() ?? 0);
        return new FolioCountResult(statistics.Count(counted.Concat(editor.Services.Controls.Counted.Of(document, notes))), lines + noteLines);
    }
}
