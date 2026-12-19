using PulseOffice.Document.Tables;

namespace PulseOffice.Document.Embedding;

public interface ITableCellMerging
{
    bool CanMerge(TableCellRange range);

    IReadOnlyList<TableMerge> Merged(IReadOnlyList<TableMerge> merges, TableCellRange range);

    TableMerge? OwnerAt(IReadOnlyList<TableMerge> merges, int row, int column);

    IReadOnlyList<TableMerge> Split(IReadOnlyList<TableMerge> merges, int row, int column);

    IReadOnlyList<TableCellFormat> WithVerticalAlign(IReadOnlyList<TableCellFormat> formats, TableCellRange range, CellVerticalAlign align);
}

public sealed class TableCellMerging : ITableCellMerging
{
    public bool CanMerge(TableCellRange range)
    {
        var cells = range.Normalized;
        return !cells.IsSingleCell && !(cells.Top == TableCellFormat.HeaderRow && cells.Bottom >= 0);
    }

    public IReadOnlyList<TableMerge> Merged(IReadOnlyList<TableMerge> merges, TableCellRange range)
    {
        ArgumentNullException.ThrowIfNull(merges);
        if (!CanMerge(range)) return merges;
        var cells = range.Normalized;
        return
        [
            .. merges.Where(merge => !Overlaps(merge, cells)),
            new TableMerge(cells.Top, cells.Left, cells.RowCount, cells.ColumnCount),
        ];
    }

    public TableMerge? OwnerAt(IReadOnlyList<TableMerge> merges, int row, int column)
    {
        ArgumentNullException.ThrowIfNull(merges);
        return merges.FirstOrDefault(merge => (merge.RowSpan > 1 || merge.ColumnSpan > 1)
            && (merge.IsOrigin(row, column) || merge.Covers(row, column)));
    }

    public IReadOnlyList<TableMerge> Split(IReadOnlyList<TableMerge> merges, int row, int column) =>
        OwnerAt(merges, row, column) is { } owner ? [.. merges.Where(merge => merge != owner)] : merges;

    public IReadOnlyList<TableCellFormat> WithVerticalAlign(IReadOnlyList<TableCellFormat> formats, TableCellRange range, CellVerticalAlign align)
    {
        ArgumentNullException.ThrowIfNull(formats);
        var cells = range.Normalized;
        var result = formats.ToList();
        for (var row = cells.Top; row <= cells.Bottom; row++)
            for (var column = cells.Left; column <= cells.Right; column++)
            {
                var existing = result.FirstOrDefault(format => format.Row == row && format.Column == column);
                result.RemoveAll(format => format.Row == row && format.Column == column);
                if (align != CellVerticalAlign.Top || existing?.Look is not null || existing?.HasLayout == true)
                    result.Add((existing ?? new TableCellFormat(row, column, align)) with { VerticalAlign = align });
            }

        return result;
    }

    private bool Overlaps(TableMerge merge, TableCellRange cells) =>
        merge.Row <= cells.Bottom && merge.Row + Math.Max(1, merge.RowSpan) - 1 >= cells.Top
        && merge.Column <= cells.Right && merge.Column + merge.ColumnSpan - 1 >= cells.Left;
}
