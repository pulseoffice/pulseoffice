using PulseOffice.Document.Commands;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.Revisions;

public sealed record TrackedRow(TableBlock Table, TableRow Row);

public interface ITrackedRows
{
    IReadOnlyList<TrackedRow> Of(TextDocument document, string changeId);

    IReadOnlySet<string> Ids(TextDocument document);

    IReadOnlyList<string> Inner(TextDocument document, TrackedChange change);

    IReadOnlyList<TableCell> CellsOf(TextDocument document, string changeId);

    void Resolve(TextDocument document, UndoStack history, TrackedChange change, RevisionVerdict verdict);

    void Reinstate(TextDocument document, UndoStack history, TrackedChange change, RevisionSignature signature);
}

public sealed class TrackedRows(IStoryCatalog stories, IBlockTree tree, IDirectTableEditing tables, IChangeMarking marking, IDeletedAnnotations annotations) : ITrackedRows
{
    public IReadOnlyList<TrackedRow> Of(TextDocument document, string changeId) =>
        [.. stories.Stories(document).SelectMany(tree.Blocks).OfType<TableBlock>()
            .SelectMany(table => table.Rows.Where(row => row.ChangeId == changeId).Select(row => new TrackedRow(table, row)))];

    public IReadOnlySet<string> Ids(TextDocument document) =>
        Tables(document).SelectMany(table => table.Rows).SelectMany(row => row.Cells.Select(cell => cell.ChangeId).Append(row.ChangeId)).OfType<string>().ToHashSet(StringComparer.Ordinal);

    public IReadOnlyList<string> Inner(TextDocument document, TrackedChange change) =>
        [.. Cells(document, change.Id).Select(found => found.Cell).Concat(Of(document, change.Id).SelectMany(tracked => tracked.Row.Cells)).Distinct()
            .SelectMany(cell => tree.Paragraphs(cell.Content)).SelectMany(paragraph => paragraph.Marks).OfType<Marks.ChangeMark>()
            .Select(mark => document.Changes.Find(mark.ChangeId)).OfType<TrackedChange>()
            .Where(inner => inner.Kind == change.Kind && inner.Id != change.Id).Select(inner => inner.Id).Distinct(StringComparer.Ordinal)];

    public IReadOnlyList<TableCell> CellsOf(TextDocument document, string changeId) => [.. Cells(document, changeId).Select(found => found.Cell)];

    private IEnumerable<TableBlock> Tables(TextDocument document) => stories.Stories(document).SelectMany(tree.Blocks).OfType<TableBlock>();

    private IReadOnlyList<(TableBlock Table, TableRow Row, TableCell Cell)> Cells(TextDocument document, string changeId) =>
        [.. Tables(document).SelectMany(table => table.Rows.SelectMany(row => row.Cells.Where(cell => cell.ChangeId == changeId).Select(cell => (table, row, cell))))];

    public void Resolve(TextDocument document, UndoStack history, TrackedChange change, RevisionVerdict verdict)
    {
        var keep = change is Insertion == (verdict == RevisionVerdict.Accept);
        if (keep)
        {
            var recorder = new EditRecorder(document, verdict == RevisionVerdict.Accept ? "accept-change" : "reject-change");
            foreach (var tracked in Of(document, change.Id))
            {
                recorder.Touch(tracked.Table);
                tracked.Row.ChangeId = null;
            }
            foreach (var (table, _, cell) in Cells(document, change.Id))
            {
                recorder.Touch(table);
                cell.ChangeId = null;
            }
            marking.Remove(document, recorder, change.Id);
            recorder.Commit(history);
            return;
        }
        var inner = Of(document, change.Id).SelectMany(tracked => tracked.Row.Cells).Concat(Cells(document, change.Id).Select(found => found.Cell)).SelectMany(cell => tree.Paragraphs(cell.Content))
            .SelectMany(paragraph => paragraph.Marks).OfType<Marks.ChangeMark>().Select(mark => mark.ChangeId).ToHashSet(StringComparer.Ordinal);
        foreach (var tracked in Of(document, change.Id))
        {
            if (Location(document, tracked) is { } at) tables.DeleteRow(document, history, at);
        }
        RemoveCells(document, history, change.Id);
        var removal = new EditRecorder(document, verdict == RevisionVerdict.Accept ? "accept-change" : "reject-change");
        foreach (var tracked in Of(document, change.Id))
        {
            removal.Touch(tracked.Table);
            tracked.Row.ChangeId = null;
        }
        marking.Remove(document, removal, change.Id);
        var referenced = stories.Paragraphs(document).SelectMany(paragraph => paragraph.Marks).OfType<Marks.ChangeMark>().Select(mark => mark.ChangeId).ToHashSet(StringComparer.Ordinal);
        foreach (var orphan in inner.Where(id => !referenced.Contains(id) && Of(document, id).Count == 0).ToList())
        {
            if (document.Changes.Find(orphan) is Deletion deletion) annotations.Release(document, removal, deletion);
            marking.Remove(document, removal, orphan);
        }
        removal.Commit(history);
    }

    public void Reinstate(TextDocument document, UndoStack history, TrackedChange change, RevisionSignature signature)
    {
        TrackedChange reversed = change is Insertion
            ? new Deletion(change.Id, signature.Author, signature.Date, new BlockContainer())
            : new Insertion(change.Id, signature.Author, signature.Date);
        var recorder = new EditRecorder(document, "reinstate-change");
        foreach (var tracked in Of(document, change.Id)) recorder.Touch(tracked.Table);
        foreach (var (table, _, _) in Cells(document, change.Id)) recorder.Touch(table);
        marking.Replace(document, recorder, reversed);
        recorder.Commit(history);
    }

    private void RemoveCells(TextDocument document, UndoStack history, string changeId)
    {
        foreach (var table in Cells(document, changeId).Select(found => found.Table).Distinct().ToList())
        {
            for (var column = table.Rows.Max(row => row.Cells.Count) - 1; column >= 0; column--)
            {
                var present = table.Rows.Where(row => column < row.Cells.Count).Select(row => row.Cells[column]).ToList();
                if (present.Count == 0 || present.Any(cell => cell.ChangeId != changeId)) continue;
                if (tables.LocateRow(document, table, 0) is { } at) tables.DeleteColumn(document, history, at with { Column = column });
            }
            var loose = new EditRecorder(document, "reject-change").Touch(table);
            foreach (var row in table.Rows)
                row.Cells.RemoveAll(cell => cell.ChangeId == changeId && row.Cells.Count > 1);
            loose.Commit(history);
        }
    }

    private TableCellLocation? Location(TextDocument document, TrackedRow tracked) =>
        tables.LocateRow(document, tracked.Table, tracked.Table.Rows.IndexOf(tracked.Row));
}
