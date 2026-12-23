using PulseOffice.Document.Commands;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;

namespace PulseOffice.Documents.Revisions;

public sealed class TrackingTableEditing(IDirectTableEditing inner, ITrackedEditing tracked, IChangeMarking marking, IRevisionAuthor author, IBlockTree tree) : ITableEditing
{
    private const string Prefix = "ct";

    public TableCellLocation? Locate(TextDocument document, string paragraphId) => inner.Locate(document, paragraphId);

    public TableCellLocation? LocateRow(TextDocument document, TableBlock table, int row) => inner.LocateRow(document, table, row);

    public DocumentEdit InsertRow(TextDocument document, UndoStack history, TableCellLocation at, bool below)
    {
        if (!document.Changes.IsRecording) return inner.InsertRow(document, history, at, below);
        using var transaction = history.BeginTransaction("insert-table-row");
        var before = new HashSet<TableRow>(at.Table.Rows, ReferenceEqualityComparer.Instance);
        inner.InsertRow(document, history, at, below);
        var recorder = new EditRecorder(document, "insert-table-row").Touch(at.Table);
        var change = Insertion(document, recorder);
        foreach (var row in at.Table.Rows.Where(row => !before.Contains(row))) row.ChangeId = change.Id;
        return recorder.Commit(history);
    }

    public DocumentEdit InsertColumn(TextDocument document, UndoStack history, TableCellLocation at, bool right)
    {
        if (!document.Changes.IsRecording) return inner.InsertColumn(document, history, at, right);
        using var transaction = history.BeginTransaction("insert-table-column");
        var before = new HashSet<TableCell>(at.Table.Rows.SelectMany(row => row.Cells), ReferenceEqualityComparer.Instance);
        inner.InsertColumn(document, history, at, right);
        var recorder = new EditRecorder(document, "insert-table-column").Touch(at.Table);
        var change = Insertion(document, recorder);
        foreach (var cell in at.Table.Rows.SelectMany(row => row.Cells).Where(cell => !before.Contains(cell))) cell.ChangeId = change.Id;
        return recorder.Commit(history);
    }

    public DocumentEdit DeleteRow(TextDocument document, UndoStack history, TableCellLocation at)
    {
        var row = at.Table.Rows[at.Row];
        if (!document.Changes.IsRecording || Find<Insertion>(document, row.ChangeId)) return inner.DeleteRow(document, history, at);
        using var transaction = history.BeginTransaction("delete-table-row");
        if (Find<Deletion>(document, row.ChangeId)) return new EditRecorder(document, "delete-table-row").Commit(history);
        var signature = author.Sign();
        foreach (var cell in row.Cells.Where(cell => !cell.Covered)) Strike(document, history, cell, signature);
        var recorder = new EditRecorder(document, "delete-table-row").Touch(at.Table);
        row.ChangeId = Deletion(document, recorder, signature).Id;
        return recorder.Commit(history);
    }

    public DocumentEdit DeleteColumn(TextDocument document, UndoStack history, TableCellLocation at)
    {
        var cells = at.Table.Rows.Where(row => at.Column < row.Cells.Count).Select(row => row.Cells[at.Column]).ToList();
        if (!document.Changes.IsRecording || cells.All(cell => Find<Insertion>(document, cell.ChangeId))) return inner.DeleteColumn(document, history, at);
        using var transaction = history.BeginTransaction("delete-table-column");
        var signature = author.Sign();
        var standing = cells.Where(cell => !Find<Deletion>(document, cell.ChangeId)).ToList();
        foreach (var cell in standing.Where(cell => !cell.Covered)) Strike(document, history, cell, signature);
        var recorder = new EditRecorder(document, "delete-table-column").Touch(at.Table);
        if (standing.Count == 0) return recorder.Commit(history);
        var change = Deletion(document, recorder, signature);
        foreach (var cell in standing) cell.ChangeId = change.Id;
        return recorder.Commit(history);
    }

    public DocumentEdit DeleteTable(TextDocument document, UndoStack history, TableCellLocation at)
    {
        if (!document.Changes.IsRecording || at.Table.Rows.All(row => Find<Insertion>(document, row.ChangeId))) return inner.DeleteTable(document, history, at);
        using var transaction = history.BeginTransaction("delete-table");
        DocumentEdit? last = null;
        for (var row = at.Table.Rows.Count - 1; row >= 0; row--)
        {
            if (at.Table.Rows[row].ChangeId is null) last = DeleteRow(document, history, at with { Row = row, Column = 0 });
        }
        return last ?? new EditRecorder(document, "delete-table").Commit(history);
    }

    private void Strike(TextDocument document, UndoStack history, TableCell cell, RevisionSignature signature)
    {
        var paragraphs = tree.Paragraphs(cell.Content).ToList();
        if (paragraphs.Count == 0 || paragraphs.All(paragraph => paragraph.Length == 0)) return;
        var last = paragraphs[^1];
        tracked.Delete(document, history, new DocumentRange(new DocumentPosition(paragraphs[0].Id, 0), new DocumentPosition(last.Id, last.Length)), signature);
    }

    private Insertion Insertion(TextDocument document, EditRecorder recorder)
    {
        var signature = author.Sign();
        var change = new Insertion(document.NextId(Prefix), signature.Author, signature.Date);
        marking.Register(document, recorder, change);
        return change;
    }

    private Deletion Deletion(TextDocument document, EditRecorder recorder, RevisionSignature signature)
    {
        var change = new Deletion(document.NextId(Prefix), signature.Author, signature.Date, new BlockContainer());
        marking.Register(document, recorder, change);
        return change;
    }

    private bool Find<T>(TextDocument document, string? changeId) where T : TrackedChange =>
        changeId is not null && document.Changes.Find(changeId) is T;
}
