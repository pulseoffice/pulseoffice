using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Spreadsheet;
using PulseOffice.Sheets.Pivot;
using PivotField = PulseOffice.Sheets.Pivot.PivotField;

namespace PulseOffice.Formats.OpenXml;

public sealed class XlsxPivotItemsWriter
{
    public RowItems? RowItems(PivotTable table, IReadOnlyList<PivotField> fields, Func<int, string, int?> itemIndexOf, bool subtotalsAtTop = false)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(itemIndexOf);
        var shown = table.Rows.Where(node => !subtotalsAtTop || node.Kind != PivotNodeKind.Subtotal);
        var items = Lines(shown.Select(node => (node, (int?)null)), fields.Count, itemIndexOf);
        return items is null ? null : new RowItems(items) { Count = (uint)items.Count };
    }

    public ColumnItems? ColumnItems(PivotTable table, IReadOnlyList<PivotField> fields, int valueCount, Func<int, string, int?> itemIndexOf)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(fields);
        ArgumentNullException.ThrowIfNull(itemIndexOf);
        var columns = table.Columns.Select(column => (column.Node, valueCount > 1 ? (int?)column.FieldIndex : null));
        var items = Lines(columns, fields.Count, itemIndexOf);
        return items is null ? null : new ColumnItems(items) { Count = (uint)items.Count };
    }

    private List<RowItem>? Lines(IEnumerable<(PivotNode Node, int? Data)> lines, int depth, Func<int, string, int?> itemIndexOf)
    {
        var result = new List<RowItem>();
        IReadOnlyList<int> previous = [];
        foreach (var (node, data) in lines)
        {
            var path = new List<int>();
            for (var level = 0; level < node.Path.Count; level++)
            {
                if (itemIndexOf(level, node.Path[level]) is not { } index) return null;
                path.Add(index);
            }
            if (data is { } value) path.Add(value);

            var item = new RowItem();
            if (data is { } shown && shown > 0) item.Index = (uint)shown;
            if (depth == 0)
            {
                if (data is { } only) item.AppendChild(new MemberPropertyIndex { Val = only == 0 ? null : only });
                result.Add(item);
                continue;
            }

            if (node.Kind == PivotNodeKind.GrandTotal)
            {
                item.ItemType = ItemValues.Grand;
                item.AppendChild(new MemberPropertyIndex());
                result.Add(item);
                previous = [];
                continue;
            }

            var repeated = node.Kind == PivotNodeKind.Subtotal || depth == 0 ? 0 : Common(previous, path);
            if (node.Kind == PivotNodeKind.Subtotal) item.ItemType = ItemValues.Default;
            if (repeated > 0) item.RepeatedItemCount = (uint)repeated;
            foreach (var index in path.Skip(repeated))
                item.AppendChild(new MemberPropertyIndex { Val = index == 0 ? null : index });
            if (!item.HasChildren) item.AppendChild(new MemberPropertyIndex());
            result.Add(item);
            previous = path;
        }
        return result;
    }

    private static int Common(IReadOnlyList<int> left, IReadOnlyList<int> right)
    {
        var count = 0;
        while (count < left.Count && count < right.Count - 1 && left[count] == right[count]) count++;
        return count;
    }
}
