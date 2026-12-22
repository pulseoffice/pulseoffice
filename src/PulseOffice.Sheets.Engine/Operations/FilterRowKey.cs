using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Engine.Operations;

public sealed class RowKey(IReadOnlyList<string> cells)
{
    public IReadOnlyList<string> Cells { get; } = cells;
}

public interface IFilterRowKey
{
    RowKey Key(Worksheet sheet, int row, int firstColumn, int columnCount);

    RowKey Of(IReadOnlyList<string> cells);

    ISet<RowKey> Distinct(bool caseSensitive);
}

public sealed class FilterRowKey : IFilterRowKey
{
    public RowKey Key(Worksheet sheet, int row, int firstColumn, int columnCount)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var cells = new string[columnCount];
        for (var index = 0; index < columnCount; index++)
        {
            var value = sheet[new CellAddress(row, firstColumn + index)].Value;
            cells[index] = Tag(value.Kind) + value.ToString();
        }
        return new RowKey(cells);
    }

    public RowKey Of(IReadOnlyList<string> cells) => new(cells);

    public ISet<RowKey> Distinct(bool caseSensitive) =>
        new HashSet<RowKey>(new CellwiseComparer(caseSensitive ? StringComparer.Ordinal : StringComparer.CurrentCultureIgnoreCase));

    private char Tag(ValueKind kind) => kind switch
    {
        ValueKind.Number => 'n',
        ValueKind.Text => 't',
        ValueKind.Boolean => 'b',
        ValueKind.Error => 'e',
        _ => '0',
    };

    private sealed class CellwiseComparer(StringComparer cells) : IEqualityComparer<RowKey>
    {
        public bool Equals(RowKey? x, RowKey? y)
        {
            if (ReferenceEquals(x, y)) return true;
            if (x is null || y is null || x.Cells.Count != y.Cells.Count) return false;
            for (var index = 0; index < x.Cells.Count; index++)
                if (!cells.Equals(x.Cells[index], y.Cells[index])) return false;
            return true;
        }

        public int GetHashCode(RowKey key)
        {
            var hash = new HashCode();
            foreach (var cell in key.Cells) hash.Add(cells.GetHashCode(cell));
            return hash.ToHashCode();
        }
    }
}
