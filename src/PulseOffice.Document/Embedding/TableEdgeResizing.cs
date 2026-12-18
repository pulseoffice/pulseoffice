using PulseOffice.Document.Tables;

namespace PulseOffice.Document.Embedding;

public interface ITableEdgeResizing
{
    DataTableObject ResizeColumn(DataTableObject table, int column, double fraction);

    DataTableObject ResizeRow(DataTableObject table, int displayedRow, double points);
}

public sealed class TableEdgeResizing(IColumnWidths widths, TableGeometry geometry) : ITableEdgeResizing
{
    public const double MinimumFraction = 0.02;
    public const double MinimumRowPoints = 4;

    public DataTableObject ResizeColumn(DataTableObject table, int column, double fraction)
    {
        ArgumentNullException.ThrowIfNull(table);
        var shares = geometry.ColumnShares(table);
        if (column < 0 || column >= shares.Count - 1 || double.IsNaN(fraction)) return table;
        var resized = widths.Normalize(widths.Resize(shares, column, fraction, MinimumFraction));
        return resized.SequenceEqual(shares) ? table : table with { Layout = table.Layout with { ColumnFractions = resized } };
    }

    public DataTableObject ResizeRow(DataTableObject table, int displayedRow, double points)
    {
        ArgumentNullException.ThrowIfNull(table);
        var heights = geometry.RowHeights(table).ToArray();
        if (displayedRow < 0 || displayedRow >= heights.Length || double.IsNaN(points)) return table;
        var height = Math.Round(Math.Max(MinimumRowPoints, points), 2);
        if (Math.Abs(heights[displayedRow] - height) < 0.01) return table;
        heights[displayedRow] = height;
        return table with { Layout = table.Layout with { RowHeights = heights } };
    }
}
