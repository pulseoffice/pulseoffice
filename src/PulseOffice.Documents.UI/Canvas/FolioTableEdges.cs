using Avalonia;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.UI.Controls.Tables;

namespace PulseOffice.Documents.UI.Canvas;

public sealed class FolioTableEdges(FolioEditor editor, FolioCanvas canvas, ITableEdgeChrome chrome)
{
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
            || editor.TableAt() is not { } at || TableBounds(at.Table.Id) is not { } bounds)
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
        if (editor.ReadOnly() || editor.TableAt() is not { } at || at.Table.Id != tableId || row < 0 || row >= at.Table.Rows.Count) return;
        var selection = new PulseOffice.Documents.Editing.Tables.TableSelection(at.At with { Row = row }, new PulseOffice.Document.Tables.TableCellRange(row, 0, row, 0));
        editor.Tables.Geometry.SetRowHeight(editor.Document, editor.History, selection, Math.Round(Math.Max(4, points), 2), true);
        editor.Normalize();
        editor.Select(editor.Anchor, editor.Caret);
    }

    public void ResizeColumn(string tableId, int column, double displayedDelta, double displayedWidth)
    {
        if (editor.ReadOnly() || editor.TableAt() is not { } at || at.Table.Id != tableId || column < 0 || column >= at.Table.Columns.Count) return;
        var table = at.Table;
        var current = table.Columns[column].ToPoints();
        editor.Cells.ResizeColumn(table, column, Math.Max(4, current + editor.Tables.Geometry.StoredColumnDelta(table, displayedDelta, displayedWidth)));
    }

    public void Add(string tableId, bool row)
    {
        if (editor.ReadOnly() || editor.TableAt() is not { } at || at.Table.Id != tableId) return;
        var table = at.Table;
        if (row) editor.Tables.Editing.InsertRow(editor.Document, editor.History, at.At with { Row = table.Rows.Count - 1 }, true);
        else editor.Tables.Editing.InsertColumn(editor.Document, editor.History, at.At with { Column = table.ColumnCount - 1 }, true);
        editor.Normalize();
        editor.Select(editor.Anchor, editor.Caret);
    }
}
