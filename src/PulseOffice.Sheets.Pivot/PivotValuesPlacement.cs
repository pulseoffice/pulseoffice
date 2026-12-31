using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public interface IPivotValuesPlacement
{
    PivotTable Arrange(PivotTable table, PivotDefinition definition);
}

public sealed class PivotValuesPlacement : IPivotValuesPlacement
{
    private sealed record Placed(PivotNode Node, int Source);

    public PivotTable Arrange(PivotTable table, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(definition);
        var count = table.Values.Count;
        if (count < 2 || table.IsEmpty || !definition.HasOwnValuesLevel) return table;

        return definition.ValuesOnRows
            ? OnRows(table, definition.In(PivotArea.Row).Count(), definition.ValuesPositionIn(PivotArea.Row), count)
            : OnColumns(table, definition.In(PivotArea.Column).Count(), definition.ValuesPositionIn(PivotArea.Column), count);
    }

    private PivotTable OnRows(PivotTable table, int fields, int position, int count)
    {
        var rows = Levelled(table.Rows, fields, position, count);
        List<PivotNode> columns = [.. table.Columns.Where((_, index) => index % count == 0).Select(column => column.Node)];
        var cells = new CellValue[rows.Count, columns.Count];
        for (var row = 0; row < rows.Count; row++)
            for (var column = 0; column < columns.Count; column++)
                cells[row, column] = rows[row] is { Node: { HasValues: true, ValueIndex: { } value } } placed
                    ? table.Value(placed.Source, column * count + value)
                    : CellValue.Empty;
        return new PivotTable([.. rows.Select(row => row.Node)], [.. columns.Select(node => new PivotColumn(node, null, -1))], cells, table.Pages, table.Values);
    }

    private PivotTable OnColumns(PivotTable table, int fields, int position, int count)
    {
        List<PivotNode> nodes = [.. table.Columns.Where((_, index) => index % count == 0).Select(column => column.Node)];
        var columns = Levelled(nodes, fields, position, count).Where(placed => placed.Node is { HasValues: true, ValueIndex: not null }).ToList();
        var cells = new CellValue[table.Rows.Count, columns.Count];
        for (var row = 0; row < table.Rows.Count; row++)
            for (var column = 0; column < columns.Count; column++)
                cells[row, column] = table.Value(row, columns[column].Source * count + columns[column].Node.ValueIndex!.Value);
        return new PivotTable(table.Rows, [.. columns.Select(placed => new PivotColumn(placed.Node, table.Values[placed.Node.ValueIndex!.Value], placed.Node.ValueIndex!.Value))], cells, table.Pages, table.Values);
    }

    private List<Placed> Levelled(IReadOnlyList<PivotNode> nodes, int fields, int position, int count)
    {
        var result = new List<Placed>();
        var end = nodes.Count;
        while (end > 0 && nodes[end - 1].Kind == PivotNodeKind.GrandTotal) end--;

        if (fields == 0)
        {
            for (var value = 0; value < count; value++) result.Add(new Placed(Node([], PivotNodeKind.Item, value, true), 0));
            return result;
        }

        Walk(0, end, 0, null, -1);
        for (var total = end; total < nodes.Count; total++)
            for (var value = 0; value < count; value++)
                result.Add(new Placed(Node([], PivotNodeKind.GrandTotal, value, true), total));
        return result;

        PivotNode Node(IReadOnlyList<string> path, PivotNodeKind kind, int? value, bool shown) =>
            new(path, kind) { ValueIndex = value, ValueLevel = position, HasValues = shown };

        void Walk(int from, int to, int depth, int? value, int owner)
        {
            var leaf = from >= to && owner >= 0;
            if (value is null && (depth == position || leaf))
            {
                IReadOnlyList<string> path = owner < 0 ? [] : nodes[owner].Path;
                for (var each = 0; each < count; each++)
                {
                    result.Add(new Placed(new PivotNode(path, PivotNodeKind.Item) { ValueIndex = each, ValueLevel = depth, HasValues = leaf }, owner));
                    if (!leaf) Walk(from, to, depth, each, owner);
                }
                return;
            }

            for (var index = from; index < to;)
            {
                var item = nodes[index];
                var next = index + 1;
                while (next < to && nodes[next].Path.Count > depth + 1) next++;
                var subtotal = next < to && nodes[next].Kind == PivotNodeKind.Subtotal ? next : -1;
                result.Add(new Placed(Node(item.Path, PivotNodeKind.Item, value, value is not null), index));
                if (value is null || next > index + 1) Walk(index + 1, next, depth + 1, value, index);
                if (subtotal >= 0)
                    foreach (var each in value is { } single ? [single] : Enumerable.Range(0, count))
                        result.Add(new Placed(Node(item.Path, PivotNodeKind.Subtotal, each, true), subtotal));
                index = subtotal >= 0 ? subtotal + 1 : next;
            }
        }
    }
}
