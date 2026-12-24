using PulseOffice.Document.Commands;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.Layout.Queries;
using PulseOffice.Documents.Styles;
using PulseOffice.Text.Rich;
using PulseOffice.Text.Spelling;

namespace PulseOffice.Documents.UI.Editing;

public sealed record FolioEditingServices(
    IDocumentEditor Editor,
    IDocumentClipboard Clipboard,
    IStoryCatalog Stories,
    IParagraphOrder Order,
    ICaretNavigator Navigator,
    ILayoutQueries Queries,
    ILayoutLines Lines,
    ILineOffsets Geometry,
    IPositionTrackerFactory Trackers,
    ICaretWord Words,
    IStyleResolver Styles,
    IWordBoundaryCorrection Boundary,
    IAutoCorrectSettings AutoCorrect,
    Func<IDocumentLayoutEngine> Engines,
    IPreeditLayout Preedit,
    IObjectFragments Objects,
    IFormatBrush Brush,
    FolioTableServices Tables,
    PulseOffice.Documents.Indexes.IGeneratedRegions Generated,
    PulseOffice.Documents.Protection.IEditGuard Guard,
    IFolioTypingAssist Assist,
    FolioControlServices Controls,
    ITextClusters Clusters,
    PulseOffice.Text.Rich.ITextCultures Cultures,
    IMoveDisplayOptions Moves,
    IFolioLayoutTextSelection Notices,
    IShapeStorySizes ShapeSizes,
    IConnectorGlue Connectors,
    IDirectFormatting Direct,
    IInlineObjectCoverage InlineObjects,
    ISelectionText SelectionText,
    IInlineObjectStops ObjectStops)
{
    public void Substitute(TextDocument document, UndoStack history, DocumentRange range, string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        var format = range.IsCollapsed || range.Start.ParagraphId != range.End.ParagraphId
            ? CharacterProperties.None
            : DirectFormatOf(document, range.Start);
        if (text.Length > 0)
        {
            Editor.InsertText(document, history, range.End, text);
            if (format != CharacterProperties.None)
                Editor.SetCharacter(document, history, new DocumentRange(range.End, range.End with { Offset = range.End.Offset + text.Length }), format);
        }
        if (!range.IsCollapsed) Editor.Delete(document, history, range);
    }

    public CharacterProperties DirectFormatOf(TextDocument document, DocumentPosition first)
    {
        if (Stories.Find(document, first.ParagraphId).Paragraph is not { } paragraph) return CharacterProperties.None;
        var position = 0;
        foreach (var run in paragraph.Content.Runs)
        {
            position += run.Text.Length;
            if (first.Offset < position) return Direct.Run(run);
        }
        return CharacterProperties.None;
    }

    public IReadOnlyList<PulseOffice.Text.Rich.TextRun> EffectiveRuns(TextDocument document, DocumentRange range)
    {
        var runs = new List<PulseOffice.Text.Rich.TextRun>();
        foreach (var paragraph in Order.Between(document, range.Start, range.End))
        {
            var content = paragraph.Content;
            var from = paragraph.Id == range.Start.ParagraphId ? range.Start.Offset : 0;
            var to = paragraph.Id == range.End.ParagraphId ? range.End.Offset : paragraph.Length;
            var position = 0;
            var source = content.Runs.Count == 0 ? [new PulseOffice.Text.Rich.TextRun(content.Text)] : content.Runs;
            foreach (var run in source)
            {
                var end = position + run.Text.Length;
                var touches = from == to ? from >= position && from <= end : end > from && position < to;
                if (touches) runs.Add(Styles.EffectiveRun(document.Styles, content, run));
                position = end;
            }
        }
        return runs;
    }
}

public sealed record FolioControlServices(
    PulseOffice.Documents.Controls.IContentControlCatalog Catalog,
    PulseOffice.Documents.Controls.IContentControlEditing Editing,
    PulseOffice.Documents.Controls.IContentControlGuard Guard,
    IContentControlPlaceholders Placeholders,
    PulseOffice.Documents.Protection.IFormFilling Forms,
    PulseOffice.Documents.Controls.ICountedText Counted);

public sealed record FolioTableServices(
    ITableEditing Editing,
    PulseOffice.Documents.Editing.Tables.ITableSelections Selections,
    PulseOffice.Documents.Editing.Tables.ITableGeometryEditing Geometry,
    PulseOffice.Documents.Editing.Tables.ITableFormulaEditing Formulas,
    PulseOffice.Documents.Editing.Tables.ITableCellFactory Cells,
    ITableMeasure Measure,
    Commands.IFolioNumberRecognition Recognition);

