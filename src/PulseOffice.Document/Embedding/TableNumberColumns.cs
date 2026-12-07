using System.Globalization;

namespace PulseOffice.Document.Embedding;

public interface ITableNumberColumns
{
    DataTableObject Settled(DataTableObject table, IReadOnlyCollection<TableCellNumber> numbers);
}

public sealed class TableNumberColumns : ITableNumberColumns
{
    public DataTableObject Settled(DataTableObject table, IReadOnlyCollection<TableCellNumber> numbers)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(numbers);
        if (numbers.Count == 0) return table;
        var found = new Dictionary<(int Row, int Column), TableCellNumber>();
        foreach (var number in numbers.Where(number => number.Row >= 0)) found.TryAdd((number.Row, number.Column), number);
        var snapshot = table.Snapshot;
        var numeric = Enumerable.Range(0, snapshot.Columns.Count).Select(column => Numeric(snapshot, found, column)).ToArray();
        if (!numeric.Any(flag => flag)) return table;
        var rows = snapshot.Rows.Select((values, row) => (IReadOnlyList<object?>)[.. values.Select((value, column) =>
            column < numeric.Length && numeric[column] && found.TryGetValue((row, column), out var number) ? number.Value : value)]).ToList();
        return table with
        {
            Snapshot = snapshot with
            {
                Columns = [.. snapshot.Columns.Select((column, index) => numeric[index] ? column with { Kind = DataValueKind.Number } : column)],
                Rows = rows,
            },
            CellNumbers = [.. found.Values.Where(number => number.Column < numeric.Length && numeric[number.Column] && Formatted(number))],
        };
    }

    private bool Numeric(DataSnapshot snapshot, Dictionary<(int Row, int Column), TableCellNumber> found, int column)
    {
        var any = false;
        for (var row = 0; row < snapshot.Rows.Count; row++)
        {
            var value = column < snapshot.Rows[row].Count ? snapshot.Rows[row][column] : null;
            if (found.ContainsKey((row, column))) any = true;
            else if (value is not null && (value is not string text || text.Length > 0)) return false;
        }
        return any;
    }

    private bool Formatted(TableCellNumber number) =>
        number.FormatCode is { Length: > 0 }
        || number.Shown != number.Value.ToString("0.########", CultureInfo.InvariantCulture)
        && number.Shown != number.Value.ToString("0.########", CultureInfo.CurrentCulture);
}
