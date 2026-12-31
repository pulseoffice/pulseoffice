using PulseOffice.Sheets.Addressing;

namespace PulseOffice.Sheets.Pivot;

public sealed record PivotSheetRow(int SheetRow, int TableRow, IReadOnlyList<int> CarriedRows)
{
    public IReadOnlyList<int> TotalRows { get; init; } = [];
}

public sealed record PivotSheetGeometry(
    CellAddress Origin,
    int PageRows,
    CellAddress Body,
    int HeaderRows,
    int RowHeaderColumns,
    IReadOnlyList<PivotSheetRow> Rows,
    int ColumnCount)
{
    public int CaptionRows { get; init; }

    public int FirstDataRow => Body.Row + HeaderRows;

    public int FirstDataColumn => Body.Column + RowHeaderColumns;

    public int LastRow => Rows.Count == 0 ? FirstDataRow : Rows[^1].SheetRow;

    public int LastColumn => FirstDataColumn + Math.Max(ColumnCount - 1, 0);

    public CellRange Extent => new(Origin, new CellAddress(LastRow, LastColumn));

    public CellRange BodyRange => new(Body, new CellAddress(LastRow, LastColumn));

    public int SheetRowOf(int tableRow) =>
        Rows.FirstOrDefault(row => row.TableRow == tableRow || row.CarriedRows.Contains(tableRow) || row.TotalRows.Contains(tableRow))?.SheetRow ?? -1;

    public IReadOnlyDictionary<int, int> SheetRowsByTableRow()
    {
        var map = new Dictionary<int, int>();
        foreach (var row in Rows)
        {
            map.TryAdd(row.TableRow, row.SheetRow);
            foreach (var carried in row.CarriedRows) map.TryAdd(carried, row.SheetRow);
            foreach (var total in row.TotalRows) map.TryAdd(total, row.SheetRow);
        }
        return map;
    }
}

public interface IPivotSheetLayout
{
    PivotSheetGeometry Plan(PivotTable table, PivotDefinition definition);

    int LabelColumn(PivotSheetGeometry geometry, PivotDefinition definition, int depth);
}

public sealed class PivotSheetLayout : IPivotSheetLayout
{
    public PivotSheetGeometry Plan(PivotTable table, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(definition);

        var origin = definition.Destination;
        var pageRows = definition.PageRowCount;
        var captionRows = definition.In(PivotArea.Column).Any() ? 1 : 0;
        var body = new CellAddress(origin.Row + pageRows + captionRows, origin.Column);
        var headerRows = Math.Max(definition.In(PivotArea.Column).Count() + (definition.HasOwnValuesLevel && !definition.ValuesOnRows ? 1 : 0), 1);
        var rowFields = definition.In(PivotArea.Row).Count() + (definition.ValuesOnRows ? 1 : 0);
        var rowHeaderColumns = definition.Layout == PivotLayout.Compact ? 1 : Math.Max(rowFields, 1);

        var rows = new List<PivotSheetRow>();
        var next = body.Row + headerRows;
        var carried = new List<int>();
        var groupRows = new Dictionary<string, int>(StringComparer.Ordinal);
        for (var index = 0; index < table.Rows.Count; index++)
        {
            var node = table.Rows[index];
            if (definition.SubtotalsAtTop && node is { Kind: PivotNodeKind.Subtotal, SpansValues: false } && groupRows.TryGetValue(KeyOf(node), out var group))
            {
                rows[group] = rows[group] with { TotalRows = [.. rows[group].TotalRows, index] };
                if (definition.InsertBlankRows && EndsItem(table.Rows, index, rowFields)) next++;
                continue;
            }
            if (definition.Layout == PivotLayout.Tabular && node.Kind == PivotNodeKind.Item && node.Depth < rowFields - 1 && !(node.IsValue && node.HasValues))
            {
                carried.Add(index);
                continue;
            }

            if (node.Kind == PivotNodeKind.Item) groupRows[KeyOf(node)] = rows.Count;
            rows.Add(new PivotSheetRow(next++, index, [.. carried]));
            carried.Clear();
            if (definition.InsertBlankRows && EndsItem(table.Rows, index, rowFields)) next++;
        }

        return new PivotSheetGeometry(origin, pageRows, body, headerRows, rowHeaderColumns, rows, table.Columns.Count) { CaptionRows = captionRows };
    }

    public int LabelColumn(PivotSheetGeometry geometry, PivotDefinition definition, int depth)
    {
        ArgumentNullException.ThrowIfNull(geometry);
        ArgumentNullException.ThrowIfNull(definition);
        return definition.Layout == PivotLayout.Compact
            ? geometry.Body.Column
            : geometry.Body.Column + Math.Clamp(depth, 0, geometry.RowHeaderColumns - 1);
    }

    private static string KeyOf(PivotNode node) => string.Join('\u0001', node.Path.Append(node.ValueIndex is { } value && node.ValueLevel < node.Path.Count ? $"\u0002{value}" : node.ValueIndex is null ? string.Empty : "\u0003"));

    private static string? Outer(PivotNode node) =>
        node.ValueLevel == 0 ? $"\u0002{node.ValueIndex}" : node.Path.Count > 0 ? node.Path[0] : null;

    private static bool EndsItem(IReadOnlyList<PivotNode> nodes, int index, int rowFields)
    {
        if (rowFields < 2 || nodes[index].Kind == PivotNodeKind.GrandTotal) return false;
        var next = index + 1 < nodes.Count ? nodes[index + 1] : null;
        if (next is null || next.Kind == PivotNodeKind.GrandTotal) return true;
        return !string.Equals(Outer(next), Outer(nodes[index]), StringComparison.Ordinal);
    }
}
