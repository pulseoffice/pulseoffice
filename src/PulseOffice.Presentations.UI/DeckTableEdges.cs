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
        var lefts = new List<double> { bounds.X };
        foreach (var share in shares) lefts.Add(lefts[^1] + share * bounds.Width);
        var tops = new List<double> { bounds.Y };
        foreach (var height in heights) tops.Add(tops[^1] + (total > 0 ? height / total * bounds.Height : 0));
        var first = table.Style.HeaderRow ? TableCellFormat.HeaderRow : 0;
        var columns = new List<TableEdgeLine>();
        for (var index = 0; index < shares.Count - 1; index++)
        {
            var border = index;
            columns.Add(new TableEdgeLine(index, lefts[index + 1], shares[index] * bounds.Width)
            {
                Segments = Segments(tops, row => table.Merges.Any(merge => merge.Row <= row + first && row + first < merge.Row + merge.RowSpan
                    && merge.Column <= border && border + 1 < merge.Column + merge.ColumnSpan)),
            });
        }
        var rows = new List<TableEdgeLine>();
        for (var index = 0; index < heights.Count - 1 && total > 0; index++)
        {
            var border = index + first;
            rows.Add(new TableEdgeLine(index, tops[index + 1], tops[index + 1] - tops[index])
            {
                Segments = Segments(lefts, column => table.Merges.Any(merge => merge.Column <= column && column < merge.Column + merge.ColumnSpan
                    && merge.Row <= border && border + 1 < merge.Row + merge.RowSpan)),
            });
        }
        return new TableEdgeGrid(columns, rows);
    }

    private IReadOnlyList<TableEdgeSegment> Segments(IReadOnlyList<double> edges, Func<int, bool> blocked)
    {
        var segments = new List<TableEdgeSegment>();
        double? start = null;
        for (var cell = 0; cell < edges.Count - 1; cell++)
        {
            if (blocked(cell))
            {
                if (start is { } open) segments.Add(new TableEdgeSegment(open, edges[cell]));
                start = null;
            }
            else start ??= edges[cell];
        }
        if (start is { } last) segments.Add(new TableEdgeSegment(last, edges[^1]));
        return segments.Count == 1 && segments[0].Start == edges[0] && segments[0].End == edges[^1] ? [] : segments;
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
