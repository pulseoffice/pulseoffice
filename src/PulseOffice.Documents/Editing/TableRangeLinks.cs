using PulseOffice.Document.Commands;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;

namespace PulseOffice.Documents.Editing;

public interface ITableRangeLinks
{
    IReadOnlyList<TableBlock> Linked(TextDocument document);

    DocumentEdit Refresh(TextDocument document, UndoStack history, string tableId, DocumentFragment fresh);

    DocumentEdit Relink(TextDocument document, UndoStack history, string tableId, SheetRangeLink? link);
}

public sealed class TableRangeLinks(IStoryCatalog stories, IFragmentAdoption adoption, IBlockTree tree) : ITableRangeLinks
{
    public IReadOnlyList<TableBlock> Linked(TextDocument document)
    {
        ArgumentNullException.ThrowIfNull(document);
        return [.. stories.Stories(document).SelectMany(tree.Blocks).OfType<TableBlock>().Where(table => table.RangeLink is not null)];
    }

    public DocumentEdit Refresh(TextDocument document, UndoStack history, string tableId, DocumentFragment fresh)
    {
        ArgumentNullException.ThrowIfNull(fresh);
        var recorder = new EditRecorder(document, "range-link-update");
        if (Locate(document, tableId) is not { Block: TableBlock target } location) return recorder.Commit(history);
        var copy = adoption.Adopt(document, recorder, fresh);
        if (copy.Blocks.Blocks.OfType<TableBlock>().FirstOrDefault() is not { } table) return recorder.Commit(history);
        table.RangeLink ??= target.RangeLink;
        table.Name = target.Name;
        recorder.Touch(location.Container);
        location.Container.RemoveAt(location.Index);
        location.Container.Insert(location.Index, table);
        return recorder.Commit(history);
    }

    public DocumentEdit Relink(TextDocument document, UndoStack history, string tableId, SheetRangeLink? link)
    {
        var recorder = new EditRecorder(document, link is null ? "range-link-break" : "range-link-source");
        if (Locate(document, tableId) is not { Block: TableBlock target } location) return recorder.Commit(history);
        var copy = (TableBlock)target.Clone();
        copy.RangeLink = link;
        recorder.Touch(location.Container);
        location.Container.RemoveAt(location.Index);
        location.Container.Insert(location.Index, copy);
        return recorder.Commit(history);
    }

    private BlockLocation? Locate(TextDocument document, string tableId) =>
        stories.Stories(document).Select(story => tree.Locate(story, tableId)).FirstOrDefault(found => found is not null);
}
