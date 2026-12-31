using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public enum PivotNodeKind { Item, Subtotal, GrandTotal }

public sealed record PivotNode(IReadOnlyList<string> Path, PivotNodeKind Kind)
{
    public int? ValueIndex { get; init; }

    public int ValueLevel { get; init; } = -1;

    public bool HasValues { get; init; } = true;

    public string Label => Path.Count == 0 ? string.Empty : Path[^1];

    public int FieldLevel => Math.Max(Path.Count - 1, 0);

    public bool IsValue => ValueIndex is not null && Kind == PivotNodeKind.Item && Path.Count == ValueLevel;

    public bool SpansValues => ValueIndex is not null && ValueLevel >= Path.Count && Kind != PivotNodeKind.Item;

    public int Depth => IsValue ? ValueLevel : Math.Max(Path.Count - 1, 0) + (ValueIndex is not null && Path.Count > ValueLevel ? 1 : 0);

    public bool IsValueLevel(int depth) => ValueIndex is not null && ValueLevel == depth;

    public int FieldLevelAt(int depth) => ValueLevel >= 0 && depth > ValueLevel ? depth - 1 : depth;
}

public sealed record PivotColumn(PivotNode Node, PivotField? Field, int FieldIndex);

public sealed record PivotPage(PivotField Field, IReadOnlyList<string> Kept, bool All);

public sealed class PivotTable
{
    private readonly CellValue[,] _cells;

    public PivotTable(
        IReadOnlyList<PivotNode> rows, IReadOnlyList<PivotColumn> columns, CellValue[,] cells, IReadOnlyList<PivotPage>? pages = null, IReadOnlyList<PivotField>? values = null)
    {
        Pages = pages ?? [];
        Values = values ?? [];
        Rows = rows ?? throw new ArgumentNullException(nameof(rows));
        Columns = columns ?? throw new ArgumentNullException(nameof(columns));
        _cells = cells ?? throw new ArgumentNullException(nameof(cells));
    }

    public IReadOnlyList<PivotPage> Pages { get; }

    public IReadOnlyList<PivotField> Values { get; }

    public IReadOnlyList<PivotNode> Rows { get; }

    public IReadOnlyList<PivotColumn> Columns { get; }

    public PivotField? FieldOf(int row, int column) =>
        Rows[row].ValueIndex is { } index && index < Values.Count ? Values[index] : Columns[column].Field;

    public PivotField? ValueOf(PivotNode node)
    {
        ArgumentNullException.ThrowIfNull(node);
        return node.ValueIndex is { } index && index < Values.Count ? Values[index] : null;
    }

    public CellValue Value(int row, int column) => _cells[row, column];

    public bool IsEmpty => Rows.Count == 0 || Columns.Count == 0;
}
