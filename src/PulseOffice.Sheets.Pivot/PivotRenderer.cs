using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public sealed record PivotLabels(string GrandTotal, string SubtotalFormat, string Empty = "")
{
    public string Quarter { get; init; } = "Q{1} {0}";

    public string All { get; init; } = "(All)";

    public string MultipleItems { get; init; } = "(Multiple Items)";

    public string RowLabels { get; init; } = "Row Labels";

    public System.Globalization.CultureInfo? Culture { get; init; }

    public string SubtotalOf(string item) => string.Format(
        Culture ?? System.Globalization.CultureInfo.CurrentCulture, SubtotalFormat, item);
}

public interface IPivotRenderer
{
    CellRange Render(
        PivotTable table, PivotDefinition definition, Worksheet destination,
        StyleCatalog styles, PivotLabels labels, NumberFormatCatalog? formats = null,
        IReadOnlyDictionary<int, int>? sourceFormats = null);

    CellRange Measure(PivotTable table, PivotDefinition definition);
}

public sealed class PivotRenderer(IPivotSheetLayout? layout = null) : IPivotRenderer
{
    private readonly IPivotSheetLayout _layout = layout ?? new PivotSheetLayout();

    public CellRange Render(
        PivotTable table, PivotDefinition definition, Worksheet destination,
        StyleCatalog styles, PivotLabels labels, NumberFormatCatalog? formats = null,
        IReadOnlyDictionary<int, int>? sourceFormats = null)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(definition);
        ArgumentNullException.ThrowIfNull(destination);
        ArgumentNullException.ThrowIfNull(styles);
        ArgumentNullException.ThrowIfNull(labels);

        var geometry = _layout.Plan(table, definition);
        var headerStyle = styles.Intern(CellStyle.Default with
        {
            Font = CellFont.Default with { Bold = true },
            BackgroundHex = "#EDF0F5",
        });

        var totalStyle = styles.Intern(CellStyle.Default with
        {
            Font = CellFont.Default with { Bold = true },
        });

        WritePages(table, geometry, destination, headerStyle, labels);

        var columnFields = definition.In(PivotArea.Column).ToList();
        var rowFields = definition.In(PivotArea.Row).ToList();
        var headerRows = geometry.HeaderRows;
        var multipleValues = definition.In(PivotArea.Value).Count() > 1;
        var body = geometry.Body;

        for (var level = 0; level < headerRows; level++)
        {
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var column = table.Columns[c];

                var isItem = column.Node.Kind != PivotNodeKind.GrandTotal && level < column.Node.Path.Count;
                var text = column.Node.Kind == PivotNodeKind.GrandTotal
                    ? (level == 0 ? labels.GrandTotal : string.Empty)
                    : isItem ? _items.Display(column.Node.Path[level], FieldAt(columnFields, level), labels) : string.Empty;

                CellValue? typed = isItem && column.Node.Kind == PivotNodeKind.Item && level == column.Node.Path.Count - 1
                    ? _items.Value(column.Node.Path[level], FieldAt(columnFields, level), labels)
                    : null;

                if (columnFields.Count == 0) { text = column.Field.Label; typed = null; }
                else if (multipleValues && level == headerRows - 1)
                {
                    text = text.Length == 0 ? column.Field.Label : $"{text} · {column.Field.Label}";
                    typed = null;
                }

                var address = new CellAddress(body.Row + level, geometry.FirstDataColumn + c);

                if (typed is { } item) destination.SetValue(address, item);
                else if (text.Length > 0) destination.SetValue(address, CellValue.Text(text));
                destination.SetStyle(address, headerStyle);
            }
        }

        for (var level = 0; level < geometry.RowHeaderColumns; level++)
        {
            var address = new CellAddress(body.Row + headerRows - 1, body.Column + level);
            var caption = definition.Layout == PivotLayout.Compact && rowFields.Count > 1 ? labels.RowLabels
                : level < rowFields.Count ? rowFields[level].Label
                : null;

            if (caption is not null) destination.SetValue(address, CellValue.Text(caption));
            destination.SetStyle(address, headerStyle);
        }

        foreach (var placed in geometry.Rows)
        {
            var r = placed.TableRow;
            var node = table.Rows[r];
            var row = placed.SheetRow;

            foreach (var carried in placed.CarriedRows)
            {
                var parent = table.Rows[carried];
                destination.SetValue(new CellAddress(row, _layout.LabelColumn(geometry, definition, parent.Depth)),
                    _items.Value(parent.Label, FieldAt(rowFields, parent.Depth), labels));
            }

            var label = node.Kind switch
            {
                PivotNodeKind.GrandTotal => CellValue.Text(labels.GrandTotal),
                PivotNodeKind.Subtotal => CellValue.Text(labels.SubtotalOf(_items.Display(node.Label, FieldAt(rowFields, node.Depth), labels))),
                _ => _items.Value(node.Label, FieldAt(rowFields, node.Depth), labels),
            };

            var labelAddress = new CellAddress(row, _layout.LabelColumn(geometry, definition, node.Depth));
            destination.SetValue(labelAddress, label);

            if (definition.Layout != PivotLayout.Compact && definition.RepeatItemLabels && node.Kind == PivotNodeKind.Item)
                for (var level = 0; level < node.Depth && level < geometry.RowHeaderColumns - 1; level++)
                    destination.SetValue(new CellAddress(row, body.Column + level), _items.Value(node.Path[level], FieldAt(rowFields, level), labels));

            var indent = definition.Layout == PivotLayout.Compact ? node.Depth : 0;
            if (node.Kind == PivotNodeKind.Item && indent > 0)
                destination.SetStyle(labelAddress, styles.Intern(CellStyle.Default with { Indent = indent }));
            else if (node.Kind != PivotNodeKind.Item)
                destination.SetStyle(labelAddress, totalStyle);

            for (var c = 0; c < table.Columns.Count; c++)
            {
                var address = new CellAddress(row, geometry.FirstDataColumn + c);
                var value = table.Value(r, c);

                if (value.IsEmpty && definition.EmptyCellText is { } empty)
                    destination.SetValue(address, CellValue.Text(empty));
                else if (!value.IsEmpty)
                    destination.SetValue(address, value);

                var isTotal = node.Kind != PivotNodeKind.Item || table.Columns[c].Node.Kind != PivotNodeKind.Item;
                var formatId = FormatIdOf(table.Columns[c].Field, formats, sourceFormats);
                if (formatId != 0)
                    destination.SetStyle(address, styles.Intern(CellStyle.Default with
                    {
                        Font = CellFont.Default with { Bold = isTotal },
                        NumberFormatId = formatId,
                    }));
                else if (isTotal)
                    destination.SetStyle(address, totalStyle);
            }
        }

        return geometry.Extent;
    }

    private void WritePages(PivotTable table, PivotSheetGeometry geometry, Worksheet destination, int headerStyle, PivotLabels labels)
    {
        for (var index = 0; index < table.Pages.Count; index++)
        {
            var page = table.Pages[index];
            var row = geometry.Origin.Row + index;
            var caption = new CellAddress(row, geometry.Origin.Column);
            destination.SetValue(caption, CellValue.Text(page.Field.Label));
            destination.SetStyle(caption, headerStyle);
            var shown = page.All ? CellValue.Text(labels.All)
                : page.Kept.Count == 1 ? _items.Value(page.Kept[0], page.Field, labels)
                : CellValue.Text(labels.MultipleItems);
            destination.SetValue(new CellAddress(row, geometry.Origin.Column + 1), shown);
        }
    }

    private readonly PivotItemCells _items = new();

    private const int PercentFormatId = 10;

    private readonly IReadOnlySet<ValueDisplayMode> _percentModes = new HashSet<ValueDisplayMode>
    {
        ValueDisplayMode.PercentOfTotal, ValueDisplayMode.PercentOfRow, ValueDisplayMode.PercentOfColumn,
        ValueDisplayMode.PercentOfParent, ValueDisplayMode.PercentOfParentColumn, ValueDisplayMode.PercentDifferenceFrom, ValueDisplayMode.PercentRunningTotal,
    };

    private readonly IReadOnlySet<PivotAggregation> _sourceShaped = new HashSet<PivotAggregation>
    {
        PivotAggregation.Sum, PivotAggregation.Average, PivotAggregation.Max, PivotAggregation.Min,
        PivotAggregation.Median, PivotAggregation.First, PivotAggregation.Last,
    };

    private readonly IReadOnlySet<ValueDisplayMode> _sourceShapedModes = new HashSet<ValueDisplayMode>
    {
        ValueDisplayMode.Normal, ValueDisplayMode.DifferenceFrom, ValueDisplayMode.RunningTotal,
    };

    private int FormatIdOf(PivotField field, NumberFormatCatalog? formats, IReadOnlyDictionary<int, int>? sourceFormats)
    {
        if (field.NumberFormat is { Length: > 0 } code && formats is not null) return formats.Register(code);
        if (_percentModes.Contains(field.DisplayMode)) return PercentFormatId;
        return !field.IsCalculated && _sourceShaped.Contains(field.Aggregation) && _sourceShapedModes.Contains(field.DisplayMode)
            && sourceFormats is not null && sourceFormats.TryGetValue(field.SourceColumnIndex, out var source) ? source : 0;
    }

    private PivotField? FieldAt(IReadOnlyList<PivotField> fields, int level) =>
        level >= 0 && level < fields.Count ? fields[level] : null;

    public CellRange Measure(PivotTable table, PivotDefinition definition)
    {
        ArgumentNullException.ThrowIfNull(table);
        ArgumentNullException.ThrowIfNull(definition);
        return _layout.Plan(table, definition).Extent;
    }
}

public sealed class PivotItemCells
{
    private readonly PivotDateLabels _dates = new();

    public string Display(string key, PivotField? field, PivotLabels labels)
    {
        if (key.Length == 0) return labels.Empty;
        if (_dates.Label(key, field, labels) is { } dated) return dated;
        var culture = labels.Culture ?? System.Globalization.CultureInfo.CurrentCulture;
        return Value(key, field, labels) switch
        {
            { Kind: ValueKind.Boolean } truth => new CultureBooleanNames(culture).Name(truth.AsBoolean()),
            { Kind: ValueKind.Number } number => number.AsNumber().ToString("R", culture),
            var other => other.ToString(),
        };
    }

    public CellValue Value(string key, PivotField? field, PivotLabels labels)
    {
        if (key.Length == 0) return CellValue.Text(labels.Empty);
        if (_dates.Label(key, field, labels) is { } dated) return CellValue.Text(dated);
        if (PivotValues.IsMarkedText(key)) return CellValue.Text(PivotValues.NameOf(key));
        if (field is { DateGrouping: DateGrouping.None, NumericGroupInterval: null } && PivotValues.BooleanOf(key) is { } truth)
            return CellValue.Boolean(truth);
        if (field is { DateGrouping: DateGrouping.None, NumericGroupInterval: null }
            && double.TryParse(key, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var number)
            && string.Equals(number.ToString("R", System.Globalization.CultureInfo.InvariantCulture), key, StringComparison.Ordinal))
            return CellValue.Number(number);
        return CellValue.Text(key);
    }
}

public sealed class PivotDateLabels
{
    public string? Label(string key, PivotField? field, PivotLabels labels)
    {
        if (field is null) return null;
        var culture = labels.Culture ?? System.Globalization.CultureInfo.CurrentCulture;
        return field.DateGrouping switch
        {
            DateGrouping.Quarters when key.Length == 7 && key[4] == '-' && key[5] == 'T'
                && int.TryParse(key.AsSpan(0, 4), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var year)
                => string.Format(culture, labels.Quarter, year, key[6]),
            DateGrouping.Months when DateTime.TryParseExact(key, "yyyy-MM", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var month)
                => month.ToString("MMM yyyy", culture),
            DateGrouping.Days when DateTime.TryParseExact(key, "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var day)
                => day.ToString("d", culture),
            _ => null,
        };
    }
}

