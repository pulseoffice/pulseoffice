using Avalonia;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Tables;

namespace PulseOffice.Documents.UI.Canvas;

public sealed class FolioTableEdges(FolioEditor editor, FolioCanvas canvas, ITableEdgeChrome chrome, PulseOffice.UI.Commands.IGuardedEdits? edits = null)
{
    private static readonly PulseOffice.UI.Commands.CommandId AddRowCommand = new("folio.table.edge.addRow");
    private static readonly PulseOffice.UI.Commands.CommandId AddColumnCommand = new("folio.table.edge.addColumn");
    private static readonly PulseOffice.UI.Commands.CommandId ResizeCommand = new("folio.table.edge.resize");

    public ITableEdgeChrome Chrome => chrome;

    public void Attach()
    {
        editor.Changed += (_, _) => Refresh();
        canvas.LayoutUpdated += (_, _) => Refresh();
        canvas.DetachedFromVisualTree += (_, _) => chrome.Hide();
    }

    public Rect? TableBounds(string tableId)
    {
        var layout = editor.DisplayLayout;
        for (var index = Math.Min(layout.Pages.Count, canvas.Slots.Count) - 1; index >= 0; index--)
        {
            if (layout.Pages[index].Tables.LastOrDefault(box => box.TableId == tableId) is not { } box) continue;
            var slot = canvas.Slots[index];
            return new Rect(slot.X + box.Bounds.X * canvas.Scale, slot.Y + box.Bounds.Y * canvas.Scale, box.Bounds.Width * canvas.Scale, box.Bounds.Height * canvas.Scale);
        }
        return null;
    }

    public void Refresh()
    {
        if (editor.ReadOnly() || editor.SelectedObjectId is not null || !canvas.IsEffectivelyVisible
            || editor.TableAt() is not { } at || editor.Cells.TableLocked(at.Table) || TableBounds(at.Table.Id) is not { } bounds)
        {
            chrome.Hide();
            return;
        }
        var grid = Grid(at.Table.Id);
        if (chrome.IsShown && chrome.Table == bounds && chrome.Grid.Same(grid)) return;
        var id = at.Table.Id;
        chrome.Show(canvas, bounds, new TableEdgeActions(() => Add(id, true), () => Add(id, false))
        {
            Grid = grid,
            ResizeRow = (row, size) => ResizeRow(id, row, size / canvas.Scale),
            ResizeColumn = (column, size) => ResizeColumn(id, column, (size - (grid.Columns.FirstOrDefault(line => line.Index == column)?.Size ?? size)) / canvas.Scale, bounds.Width / canvas.Scale),
        });
    }

    public TableEdgeGrid Grid(string id)
    {
        var layout = editor.DisplayLayout;
        for (var index = Math.Min(layout.Pages.Count, canvas.Slots.Count) - 1; index >= 0; index--)
        {
            if (layout.Pages[index].Tables.LastOrDefault(box => box.TableId == id) is not { } box) continue;
            var slot = canvas.Slots[index];
            var rows = box.Cells.Where(cell => cell.TableId == id).GroupBy(cell => cell.Row).OrderBy(group => group.Key)
                .Select(group =>
                {
                    var top = group.Min(cell => cell.Bounds.Y);
                    var bottom = group.Max(cell => cell.Bounds.Y + cell.Bounds.Height);
                    return new TableEdgeLine(group.Key, slot.Y + bottom * canvas.Scale, (bottom - top) * canvas.Scale);
                })
                .ToList();
            var table = editor.TableAt() is { } at && at.Table.Id == id ? at.Table : null;
            List<TableEdgeLine> columns = table is null ? [] : [.. box.Cells.Where(cell => cell.TableId == id && cell.Row < table.Rows.Count)
                .GroupBy(cell => cell.Column + Math.Max(1, table.Rows[cell.Row].Cells.ElementAtOrDefault(cell.Column)?.ColumnSpan ?? 1) - 1)
                .OrderBy(group => group.Key)
                .Select(group =>
                {
                    var right = group.Max(cell => cell.Bounds.X + cell.Bounds.Width);
                    var width = group.Key < table.Columns.Count ? table.Columns[group.Key].ToPoints() : 0;
                    return new TableEdgeLine(group.Key, slot.X + right * canvas.Scale, width * canvas.Scale);
                })];
            return new TableEdgeGrid(columns, rows);
        }
        return TableEdgeGrid.None;
    }

    public void ResizeRow(string tableId, int row, double points)
    {
        if (editor.TableAt() is not { } at || at.Table.Id != tableId || row < 0 || row >= at.Table.Rows.Count || editor.Cells.RefusesTable(at.Table)) return;
        var selection = new PulseOffice.Documents.Editing.Tables.TableSelection(at.At with { Row = row }, new PulseOffice.Document.Tables.TableCellRange(row, 0, row, 0));
        Guarded(ResizeCommand, () => editor.Tables.Geometry.SetRowHeight(editor.Document, editor.History, selection, Math.Round(Math.Max(4, points), 2), true));
    }

    public void ResizeColumn(string tableId, int column, double displayedDelta, double displayedWidth)
    {
        if (editor.TableAt() is not { } at || at.Table.Id != tableId || column < 0 || column >= at.Table.Columns.Count || editor.Cells.RefusesTable(at.Table)) return;
        var table = at.Table;
        var current = table.Columns[column].ToPoints();
        var points = Math.Max(4, current + editor.Tables.Geometry.StoredColumnDelta(table, displayedDelta, displayedWidth));
        Guarded(ResizeCommand, () => editor.Tables.Geometry.ResizeColumn(editor.Document, editor.History, table, column, points));
    }

    public void Add(string tableId, bool row)
    {
        if (editor.TableAt() is not { } at || at.Table.Id != tableId || editor.Cells.RefusesTable(at.Table)) return;
        var table = at.Table;
        Guarded(row ? AddRowCommand : AddColumnCommand, () =>
        {
            if (row) editor.Tables.Editing.InsertRow(editor.Document, editor.History, at.At with { Row = table.Rows.Count - 1 }, true);
            else editor.Tables.Editing.InsertColumn(editor.Document, editor.History, at.At with { Column = table.ColumnCount - 1 }, true);
        });
    }

    private void Guarded(PulseOffice.UI.Commands.CommandId command, Action edit)
    {
        editor.History.EndMerging();
        if (edits is null) edit();
        else edits.Run(command, PulseOffice.Foundation.Modules.ModuleKind.Documents, edit);
        editor.History.EndMerging();
        editor.Normalize();
        editor.Select(editor.Anchor, editor.Caret);
    }
}
