using System.Globalization;

namespace PulseOffice.Document.Tables;

public enum TableSortKind
{
    Alphanumeric,
    Numeric,
    Date,
}

public sealed record TableSortKey(int Column, bool Descending = false, TableSortKind Kind = TableSortKind.Alphanumeric);

public interface ITableSorter
{
    IReadOnlyList<int> Order(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<TableSortKey> keys, CultureInfo culture);

    bool IsNumber(string text, CultureInfo culture);

    bool IsDate(string text, CultureInfo culture);

    TableSortKind Detect(IEnumerable<string> values, CultureInfo culture);

    TableSortKind Resolve(int choice, IEnumerable<string> values, CultureInfo culture);
}

public sealed class TableSorter : ITableSorter
{
    public IReadOnlyList<int> Order(IReadOnlyList<IReadOnlyList<string>> rows, IReadOnlyList<TableSortKey> keys, CultureInfo culture)
    {
        var comparer = StringComparer.Create(culture, CompareOptions.IgnoreCase);
        var indexes = Enumerable.Range(0, rows.Count).ToList();
        indexes.Sort((a, b) =>
        {
            foreach (var key in keys)
            {
                var left = Text(rows[a], key.Column);
                var right = Text(rows[b], key.Column);
                var blanks = (left.Length == 0).CompareTo(right.Length == 0);
                if (blanks != 0) return blanks;
                var result = Compare(left, right, key.Kind, comparer, culture);
                if (result != 0) return key.Descending ? -result : result;
            }
            return a.CompareTo(b);
        });
        return indexes;
    }

    private string Text(IReadOnlyList<string> row, int column) => column >= 0 && column < row.Count ? row[column].Trim() : string.Empty;

    private int Compare(string a, string b, TableSortKind kind, StringComparer comparer, CultureInfo culture)
    {
        if (kind != TableSortKind.Alphanumeric)
        {
            var left = kind == TableSortKind.Date ? Date(a, culture) : Number(a, culture);
            var right = kind == TableSortKind.Date ? Date(b, culture) : Number(b, culture);
            if (left is { } x && right is { } y) return x.CompareTo(y);
            if (left is not null) return -1;
            if (right is not null) return 1;
        }
        if (a.Length == 0 && b.Length == 0) return 0;
        if (a.Length == 0) return 1;
        if (b.Length == 0) return -1;
        return comparer.Compare(a, b);
    }

    private double? Number(string text, CultureInfo culture) =>
        double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, culture, out var value) ? value
        : double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var invariant) ? invariant
        : null;

    public bool IsNumber(string text, CultureInfo culture) => Number(text.Trim(), culture) is not null;

    public bool IsDate(string text, CultureInfo culture) => Date(text.Trim(), culture) is not null;

    public TableSortKind Detect(IEnumerable<string> values, CultureInfo culture)
    {
        var filled = values.Select(text => text.Trim()).Where(text => text.Length > 0).ToList();
        if (filled.Count == 0) return TableSortKind.Alphanumeric;
        if (filled.All(text => IsNumber(text, culture))) return TableSortKind.Numeric;
        return filled.All(text => IsDate(text, culture)) ? TableSortKind.Date : TableSortKind.Alphanumeric;
    }

    public TableSortKind Resolve(int choice, IEnumerable<string> values, CultureInfo culture) => choice switch
    {
        1 => TableSortKind.Alphanumeric,
        2 => TableSortKind.Numeric,
        3 => TableSortKind.Date,
        _ => Detect(values, culture),
    };

    private double? Date(string text, CultureInfo culture) =>
        DateTime.TryParse(text, culture, DateTimeStyles.AllowWhiteSpaces, out var value) ? value.ToOADate()
        : DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AllowWhiteSpaces, out var invariant) ? invariant.ToOADate()
        : null;
}
