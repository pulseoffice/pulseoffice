using PulseOffice.Document.Embedding;
using PulseOffice.Document.Tables;
using PulseOffice.UI.Controls.Tables;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckTableEdges(DeckViewState state, ITableStructure structure, ITableEdgeResizing resizing, TableGeometry geometry, ITableEdgeChrome chrome, PulseOffice.UI.Commands.IGuardedEdits? edits = null)
{
    private static readonly PulseOffice.UI.Commands.CommandId EdgeCommand = new("deck.table.edge");

    public ITableEdgeChrome Chrome => chrome;

    public void Attach()
    {
        state.SelectedChanged += (_, _) => Refresh();
        state.Canvas.LayoutUpdated += (_, _) => Refresh();
        state.Canvas.DetachedFromVisualTree += (_, _) => chrome.Hide();
    }

    public void Refresh()
    {
        if (state.Actions.IsReadOnly || state.Mode != DeckViewMode.Normal || !state.Canvas.IsEffectivelyVisible
            || state.Current is not { } slide || state.Selected is null
            || slide.Find(state.Selected.Id) is not ObjectElement { Content: DataTableObject table } element)
        {
            chrome.Hide();
            return;
        }
        var bounds = state.Canvas.BoundsOf(element);
        var grid = Grid(table, bounds);
        if (chrome.IsShown && chrome.Table == bounds && chrome.Grid.Same(grid)) return;
        var id = element.Id;
        var total = TableMetrics.TotalHeight(table);
        chrome.Show(state.Canvas, bounds, new TableEdgeActions(() => Add(slide, id, true), () => Add(slide, id, false))
        {
            Grid = grid,
            ResizeColumn = (column, size) => Resize(slide, id, data => resizing.ResizeColumn(data, column, bounds.Width > 0 ? size / bounds.Width : double.NaN)),
            ResizeRow = (row, size) => Resize(slide, id, data => resizing.ResizeRow(data, row, bounds.Height > 0 ? size * total / bounds.Height : double.NaN)),
        });
    }

    public TableEdgeGrid Grid(DataTableObject table, Avalonia.Rect bounds)
    {
        var shares = geometry.ColumnShares(table);
        var heights = geometry.RowHeights(table);
        var total = heights.Sum();
        var columns = new List<TableEdgeLine>();
        var x = bounds.X;
        for (var index = 0; index < shares.Count - 1; index++)
        {
            x += shares[index] * bounds.Width;
            columns.Add(new TableEdgeLine(index, x, shares[index] * bounds.Width));
        }
        var rows = new List<TableEdgeLine>();
        var y = bounds.Y;
        for (var index = 0; index < heights.Count && total > 0; index++)
        {
            var size = heights[index] / total * bounds.Height;
            y += size;
            rows.Add(new TableEdgeLine(index, y, size));
        }
        return new TableEdgeGrid(columns, rows);
    }

    public void Resize(Slide slide, string id, Func<DataTableObject, DataTableObject> change)
    {
        if (state.Actions.IsReadOnly || slide.Find(id) is not ObjectElement { Content: DataTableObject }) return;
        Guarded(() => state.Actions.EditTable(slide, id, change));
    }

    public void Add(Slide slide, string id, bool row)
    {
        if (state.Actions.IsReadOnly || slide.Find(id) is not ObjectElement { Content: DataTableObject }) return;
        Guarded(() => state.Actions.EditTable(slide, id, table => row
            ? structure.InsertRow(table, table.Snapshot.Rows.Count)
            : structure.InsertColumn(table, table.Snapshot.Columns.Count,
                new DataColumn(string.Empty, DataValueKind.Text))));
    }

    private void Guarded(Action edit)
    {
        if (edits is null) edit();
        else edits.Run(EdgeCommand, PulseOffice.Foundation.Modules.ModuleKind.Presentations, edit);
    }
}
