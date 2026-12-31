using Avalonia;

namespace PulseOffice.UI.Controls.Tables;

public sealed record TableEdgeCell(int Row, int Column, int RowSpan, int ColumnSpan, Rect Bounds)
{
    public int LastRow => Row + Math.Max(1, RowSpan) - 1;

    public int LastColumn => Column + Math.Max(1, ColumnSpan) - 1;
}

public sealed class TableEdgeLines
{
    private const double Tolerance = 0.5;

    public TableEdgeGrid Of(IReadOnlyList<TableEdgeCell> cells, Func<int, double> columnSize)
    {
        ArgumentNullException.ThrowIfNull(cells);
        ArgumentNullException.ThrowIfNull(columnSize);
        if (cells.Count == 0) return TableEdgeGrid.None;
        var top = cells.Min(cell => cell.Bounds.Y);
        var bottom = cells.Max(cell => cell.Bounds.Bottom);
        var left = cells.Min(cell => cell.Bounds.X);
        var right = cells.Max(cell => cell.Bounds.Right);
        var columns = cells.GroupBy(cell => cell.LastColumn).OrderBy(group => group.Key)
            .Select(group => new TableEdgeLine(group.Key, group.Max(cell => cell.Bounds.Right), columnSize(group.Key))
            {
                Segments = Joined(group.Select(cell => new TableEdgeSegment(cell.Bounds.Y, cell.Bounds.Bottom)), top, bottom),
            })
            .ToList();
        var rows = new List<TableEdgeLine>();
        var (previousRow, previousBottom) = (cells.Min(cell => cell.Row) - 1, top);
        foreach (var group in cells.GroupBy(cell => cell.LastRow).OrderBy(group => group.Key))
        {
            var edge = group.Max(cell => cell.Bounds.Bottom);
            var starting = cells.Where(cell => cell.Row == group.Key).Select(cell => cell.Bounds.Y).ToList();
            var size = starting.Count > 0 ? edge - starting.Min() : (edge - previousBottom) / Math.Max(1, group.Key - previousRow);
            rows.Add(new TableEdgeLine(group.Key, edge, size)
            {
                Segments = Joined(group.Select(cell => new TableEdgeSegment(cell.Bounds.X, cell.Bounds.Right)), left, right),
            });
            (previousRow, previousBottom) = (group.Key, edge);
        }
        return new TableEdgeGrid(columns, rows);
    }

    private IReadOnlyList<TableEdgeSegment> Joined(IEnumerable<TableEdgeSegment> parts, double from, double to)
    {
        var joined = new List<TableEdgeSegment>();
        foreach (var part in parts.OrderBy(part => part.Start))
        {
            if (joined.Count > 0 && part.Start <= joined[^1].End + Tolerance) joined[^1] = joined[^1] with { End = Math.Max(joined[^1].End, part.End) };
            else joined.Add(part);
        }
        return joined.Count == 1 && Math.Abs(joined[0].Start - from) <= Tolerance && Math.Abs(joined[0].End - to) <= Tolerance ? [] : joined;
    }
}
