using PulseOffice.Document.Tables;

namespace PulseOffice.Document.Embedding;

public interface ITableCellMerging
{
    bool CanMerge(TableCellRange range);

    IReadOnlyList<TableMerge> Merged(IReadOnlyList<TableMerge> merges, TableCellRange range);

    DataTableObject Merge(DataTableObject table, TableCellRange range);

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

    public DataTableObject Merge(DataTableObject table, TableCellRange range)
    {
        ArgumentNullException.ThrowIfNull(table);
        if (!CanMerge(range)) return table;
        var cells = range.Normalized;
        var merged = table with { Merges = Merged(table.Merges, cells) };
        var filled = new List<(int Row, int Column, TableCellText Text)>();
        for (var row = cells.Top; row <= cells.Bottom; row++)
            for (var column = cells.Left; column <= cells.Right; column++)
                if (PlainAt(table, row, column) is { Length: > 0 } plain)
                    filled.Add((row, column, table.CellTexts.FirstOrDefault(text => text.Row == row && text.Column == column && text.Matches(plain))
                        ?? new TableCellText(row, column, [.. plain.Split('\n').Select(line => new TableCellParagraph([new TableTextRun(line)]))])));
        if (filled.Count == 0 || (filled.Count == 1 && filled[0].Row == cells.Top && filled[0].Column == cells.Left)) return merged;

        var combined = new TableCellText(cells.Top, cells.Left, [.. filled.SelectMany(cell => cell.Text.Paragraphs)]);
        var result = merged with
        {
            CellTexts =
            [
                .. merged.CellTexts.Where(text => !cells.Contains(text.Row, text.Column)),
                .. (combined.IsPlain ? Array.Empty<TableCellText>() : [combined]),
            ],
        };
        for (var row = cells.Top; row <= cells.Bottom; row++)
            for (var column = cells.Left; column <= cells.Right; column++)
                result = WithPlain(result, row, column, row == cells.Top && column == cells.Left ? combined.PlainText : string.Empty);
        return result;
    }

    private static string? PlainAt(DataTableObject table, int row, int column)
    {
        if (column < 0 || column >= table.Snapshot.Columns.Count) return null;
        if (row == TableCellFormat.HeaderRow) return table.Snapshot.Columns[column].Name;
        if (row < 0 || row >= table.Snapshot.Rows.Count) return null;
        var values = table.Snapshot.Rows[row];
        return column < values.Count ? Convert.ToString(values[column], System.Globalization.CultureInfo.CurrentCulture) ?? string.Empty : string.Empty;
    }

    private static DataTableObject WithPlain(DataTableObject table, int row, int column, string text)
    {
        var snapshot = table.Snapshot;
        if (column < 0 || column >= snapshot.Columns.Count) return table;
        if (row == TableCellFormat.HeaderRow)
            return table with { Snapshot = snapshot with { Columns = [.. snapshot.Columns.Select((c, i) => i == column ? c with { Name = text } : c)] } };
        if (row < 0 || row >= snapshot.Rows.Count) return table;
        var values = snapshot.Rows[row];
        if (column >= values.Count && text.Length == 0) return table;
        object?[] copy = [.. values, .. Enumerable.Repeat<object?>(string.Empty, Math.Max(0, column + 1 - values.Count))];
        copy[column] = text;
        return table with { Snapshot = snapshot with { Rows = [.. snapshot.Rows.Select((existing, index) => index == row ? copy : existing)] } };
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
