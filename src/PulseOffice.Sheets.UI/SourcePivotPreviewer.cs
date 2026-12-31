using PulseOffice.Sheets.Pivot;

namespace PulseOffice.Sheets.UI;

public interface IPivotPreviewer
{
    IReadOnlyList<IReadOnlyList<string>> Preview(IReadOnlyList<PivotField> fields, int rows, int columns);

    IReadOnlyList<string> Items(PivotField field);

    string ItemLabel(PivotField field, string key);

    bool IsNumeric(int column);

    bool IsDate(int column);

    bool IsFormulaValid(string formula);
}

public sealed class SourcePivotPreviewer(IPivotEngine engine, IPivotSource source, PivotLabels labels, IPivotFormulas? formulas = null) : IPivotPreviewer
{
    private readonly PivotItemCells _cells = new();
    private readonly IPivotFormulas _formulas = formulas ?? new PivotFormulas(new Engine.Parsing.FormulaParser());

    public bool IsFormulaValid(string formula)
    {
        ArgumentNullException.ThrowIfNull(formula);
        var compiled = _formulas.Compile(formula, source.Headers);
        return compiled.IsValid && compiled.Columns.Count > 0;
    }

    public string ItemLabel(PivotField field, string key)
    {
        ArgumentNullException.ThrowIfNull(field);
        ArgumentNullException.ThrowIfNull(key);
        return _cells.Display(key, field, labels);
    }

    public bool IsDate(int column) => source.IsDateColumn(column);

    public bool IsNumeric(int column)
    {
        if (IsDate(column)) return false;
        var numbers = 0;
        var rows = Math.Min(source.RowCount, 20);
        for (var row = 0; row < rows; row++)
            if (source.ValueAt(row, column).Kind == Values.ValueKind.Number) numbers++;
        return rows > 0 && numbers * 2 > rows;
    }

    public IReadOnlyList<IReadOnlyList<string>> Preview(IReadOnlyList<PivotField> fields, int rows, int columns)
    {
        var table = engine.Build(new PivotDefinition
        {
            Id = "preview",
            Name = "preview",
            SourceSheet = string.Empty,
            SourceRange = default,
            DestinationSheet = string.Empty,
            Destination = Addressing.CellAddress.First,
            Fields = fields,
        }, source);
        if (table.IsEmpty) return [];
        var rowFields = fields.Where(field => field.Area == PivotArea.Row).OrderBy(field => field.AreaOrder).ToList();
        var columnFields = fields.Where(field => field.Area == PivotArea.Column).OrderBy(field => field.AreaOrder).ToList();

        var shownColumns = Kept(table.Columns.Count, columns - 1, index => table.Columns[index].Node.Kind == PivotNodeKind.GrandTotal);
        var lines = Enumerable.Range(0, table.Rows.Count).Where(index => table.Rows[index].Kind != PivotNodeKind.Subtotal).ToList();
        var shownRows = Kept(lines.Count, rows - 1, index => table.Rows[lines[index]].Kind == PivotNodeKind.GrandTotal).Select(index => lines[index]);
        var result = new List<IReadOnlyList<string>>
        {
            (List<string>)[string.Empty, .. shownColumns.Select(column => columnFields.Count > 0 ? Header(table.Columns[column], columnFields) : table.Columns[column].Field?.Label ?? string.Empty)],
        };
        foreach (var row in shownRows)
            result.Add((List<string>)[new string(' ', table.Rows[row].Depth * 2) + Label(table.Rows[row], rowFields),
                .. shownColumns.Select(column => Written(table.Value(row, column), table.FieldOf(row, column)))]);
        return result;
    }

    private List<int> Kept(int count, int room, Func<int, bool> isTotal)
    {
        if (room <= 0) return [];
        if (count <= room) return [.. Enumerable.Range(0, count)];
        var totals = Enumerable.Range(0, count).Where(isTotal).TakeLast(Math.Max(room - 1, 0)).ToList();
        return [.. Enumerable.Range(0, count).Where(index => !isTotal(index)).Take(room - totals.Count), .. totals];
    }

    private string Written(Values.CellValue value, PivotField? field)
    {
        if (value.Kind != Values.ValueKind.Number) return value.ToString();
        var number = value.AsNumber();
        var format = field?.NumberFormat is { Length: > 0 } code && code.Contains('%', StringComparison.Ordinal) ? "0.##%"
            : Math.Abs(number) is > 0 and < 0.01 ? "G4"
            : "#,0.##";
        return number.ToString(format, System.Globalization.CultureInfo.CurrentCulture);
    }

    public IReadOnlyList<string> Items(PivotField field)
    {
        ArgumentNullException.ThrowIfNull(field);
        var probe = field with
        {
            Area = PivotArea.Row, AreaOrder = 0, ExcludedValues = [], TopFilter = null, SortByValue = null,
            SortDescending = false, ShowSubtotals = false,
        };
        var table = engine.Build(new PivotDefinition
        {
            Id = "items",
            Name = "items",
            SourceSheet = string.Empty,
            SourceRange = default,
            DestinationSheet = string.Empty,
            Destination = Addressing.CellAddress.First,
            Fields = [probe, new PivotField { SourceName = field.SourceName, SourceColumnIndex = field.SourceColumnIndex, Area = PivotArea.Value, Aggregation = PivotAggregation.Count }],
        }, source);
        return [.. table.Rows.Where(row => row.Kind == PivotNodeKind.Item).Select(row => row.Label).Distinct(StringComparer.Ordinal)];
    }

    private string Header(PivotColumn column, IReadOnlyList<PivotField> columnFields) =>
        column.Node.Kind == PivotNodeKind.Item
            ? string.Join(" · ", column.Node.Path.Select((part, level) => Shown(part, level, columnFields)).Append(column.Field?.Label ?? string.Empty).Where(part => part.Length > 0))
            : Label(column.Node, columnFields);

    private string Label(PivotNode node, IReadOnlyList<PivotField> axis) => node.Kind switch
    {
        PivotNodeKind.GrandTotal => labels.GrandTotal,
        PivotNodeKind.Subtotal => string.Format(System.Globalization.CultureInfo.CurrentCulture, labels.SubtotalFormat, Shown(node.Label, node.Depth, axis)),
        _ => Shown(node.Label, node.Depth, axis),
    };

    private string Shown(string key, int level, IReadOnlyList<PivotField> axis) =>
        level < axis.Count ? _cells.Display(key, axis[level], labels) : key;
}
