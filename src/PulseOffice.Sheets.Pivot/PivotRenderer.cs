using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Formatting;
using PulseOffice.Sheets.Styling;
using PulseOffice.Sheets.Values;

namespace PulseOffice.Sheets.Pivot;

public sealed record PivotLabels(string GrandTotal, string SubtotalFormat, string Empty = "")
{
    public string Quarter { get; init; } = "Q{1} {0}";

    public string QuarterPart { get; init; } = "Q{0}";

    public string All { get; init; } = "(All)";

    public string MultipleItems { get; init; } = "(Multiple Items)";

    public string RowLabels { get; init; } = "Row Labels";

    public string ColumnLabels { get; init; } = "Column Labels";

    public string Values { get; init; } = "Values";

    public bool NewSheetsRightToLeft { get; init; }

    public System.Globalization.CultureInfo? Culture { get; init; }

    public IReadOnlyDictionary<PivotAggregation, string> AggregationNames { get; init; } = new Dictionary<PivotAggregation, string>();

    public string ValueCaptionFormat { get; init; } = "{0} of {1}";

    public string ValueCaptionOf(PivotField field) =>
        field.DisplayName is null && !field.IsCalculated && AggregationNames.TryGetValue(field.Aggregation, out var name)
            ? string.Format(Culture ?? System.Globalization.CultureInfo.CurrentCulture, ValueCaptionFormat, name, field.SourceName)
            : field.Label;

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

        WritePages(table, geometry, destination, styles, headerStyle, labels, sourceFormats);

        var columnFields = definition.In(PivotArea.Column).ToList();
        var rowFields = definition.In(PivotArea.Row).ToList();
        var headerRows = geometry.HeaderRows;
        var multipleValues = definition.In(PivotArea.Value).Count() > 1 && !definition.HasOwnValuesLevel;
        var body = geometry.Body;

        for (var level = 0; level < headerRows; level++)
        {
            for (var c = 0; c < table.Columns.Count; c++)
            {
                var column = table.Columns[c];

                var ownCaption = table.ValueOf(column.Node) is { } value ? labels.ValueCaptionOf(value) : null;
                var item = column.Node.FieldLevelAt(level);
                var isItem = column.Node.Kind != PivotNodeKind.GrandTotal && !column.Node.IsValueLevel(level) && item < column.Node.Path.Count;
                var text = column.Node.Kind == PivotNodeKind.GrandTotal
                    ? (level == 0 ? Captioned(labels.GrandTotal, ownCaption) : string.Empty)
                    : isItem ? _items.Display(column.Node.Path[item], FieldAt(columnFields, item), labels)
                    : column.Node.IsValueLevel(level) ? ownCaption ?? string.Empty
                    : string.Empty;

                CellValue? typed = isItem && column.Node.Kind == PivotNodeKind.Item && item == column.Node.Path.Count - 1
                    ? _items.Value(column.Node.Path[item], FieldAt(columnFields, item), labels)
                    : null;

                if (column.Field is { } field && columnFields.Count == 0) { text = labels.ValueCaptionOf(field); typed = null; }
                else if (column.Field is { } measured && multipleValues && level == headerRows - 1)
                {
                    text = Captioned(text, labels.ValueCaptionOf(measured));
                    typed = null;
                }

                var address = new CellAddress(body.Row + level, geometry.FirstDataColumn + c);

                if (typed is { } shownItem) destination.SetValue(address, shownItem);
                else if (text.Length > 0) destination.SetValue(address, CellValue.Text(text));
                destination.SetStyle(address, typed is { } shown && ItemFormatOf(FieldAt(columnFields, item), shown, sourceFormats) is var format and not 0
                    ? styles.Intern(styles.Get(headerStyle) with { NumberFormatId = format })
                    : headerStyle);
            }
        }

        if (geometry.CaptionRows > 0)
        {
            var values = definition.In(PivotArea.Value).ToList();
            var captionRow = body.Row - 1;
            for (var column = body.Column; column <= geometry.LastColumn; column++)
                destination.SetStyle(new CellAddress(captionRow, column), headerStyle);
            var caption = values.Count == 1 ? labels.ValueCaptionOf(values[0]) : values.Count > 1 && !definition.ValuesOnRows ? labels.Values : null;
            if (caption is not null) destination.SetValue(new CellAddress(captionRow, body.Column), CellValue.Text(caption));
            destination.SetValue(new CellAddress(captionRow, geometry.FirstDataColumn), CellValue.Text(
                definition.Layout == PivotLayout.Compact ? labels.ColumnLabels : FieldAt(columnFields, 0)?.Label ?? labels.ColumnLabels));
        }

        var valuesLevel = definition.ValuesOnRows ? definition.ValuesPositionIn(PivotArea.Row) : -1;
        var rowLevels = rowFields.Count + (definition.ValuesOnRows ? 1 : 0);
        for (var level = 0; level < geometry.RowHeaderColumns; level++)
        {
            var address = new CellAddress(body.Row + headerRows - 1, body.Column + level);
            var caption = definition.Layout == PivotLayout.Compact && (rowFields.Count > 0 || definition.ValuesOnRows) ? labels.RowLabels
                : valuesLevel == level ? labels.Values
                : FieldAt(rowFields, valuesLevel >= 0 && level > valuesLevel ? level - 1 : level)?.Label;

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
                WriteItem(destination, new CellAddress(row, _layout.LabelColumn(geometry, definition, parent.Depth)), parent, parent.Depth, table, rowFields, styles, labels, sourceFormats);
            }
            var measure = table.ValueOf(node) is { } own ? labels.ValueCaptionOf(own) : null;

            var label = node.Kind switch
            {
                PivotNodeKind.GrandTotal => CellValue.Text(Captioned(labels.GrandTotal, measure)),
                PivotNodeKind.Subtotal => CellValue.Text(Captioned(labels.SubtotalOf(_items.Display(node.Label, FieldAt(rowFields, node.FieldLevel), labels)), node.SpansValues ? measure : null)),
                _ when node.IsValue => CellValue.Text(measure ?? string.Empty),
                _ => _items.Value(node.Label, FieldAt(rowFields, node.FieldLevel), labels),
            };

            var labelAddress = new CellAddress(row, _layout.LabelColumn(geometry, definition, node.Depth));
            destination.SetValue(labelAddress, label);
            var itemFormat = node.Kind == PivotNodeKind.Item && !node.IsValue ? ItemFormatOf(FieldAt(rowFields, node.FieldLevel), label, sourceFormats) : 0;

            if (definition.Layout != PivotLayout.Compact && definition.RepeatItemLabels && node.Kind == PivotNodeKind.Item)
                for (var level = 0; level < node.Depth && level < geometry.RowHeaderColumns - 1; level++)
                    WriteItem(destination, new CellAddress(row, body.Column + level), node, level, table, rowFields, styles, labels, sourceFormats);

            var indent = definition.Layout == PivotLayout.Compact ? node.Depth : 0;
            var groupRow = node.Kind == PivotNodeKind.Item && node.Depth < rowLevels - 1 && !(node.IsValue && node.HasValues);
            var rowIsTotal = node.Kind != PivotNodeKind.Item || groupRow;
            if (node.Kind == PivotNodeKind.Item && (indent > 0 || groupRow))
                destination.SetStyle(labelAddress, styles.Intern(CellStyle.Default with { Indent = indent, NumberFormatId = itemFormat, Font = CellFont.Default with { Bold = groupRow } }));
            else if (itemFormat != 0)
                destination.SetStyle(labelAddress, styles.Intern(CellStyle.Default with { NumberFormatId = itemFormat }));
            else if (node.Kind != PivotNodeKind.Item)
                destination.SetStyle(labelAddress, totalStyle);

            for (var c = 0; node.HasValues && c < table.Columns.Count; c++)
            {
                var address = new CellAddress(row, geometry.FirstDataColumn + c);
                var value = table.Value(r, c);

                if (value.IsEmpty && definition.EmptyCellText is { } empty)
                    destination.SetValue(address, CellValue.Text(empty));
                else if (!value.IsEmpty)
                    destination.SetValue(address, value);

                var isTotal = rowIsTotal || (columnFields.Count > 0 && table.Columns[c].Node.Kind != PivotNodeKind.Item);
                var formatId = table.FieldOf(r, c) is { } measured ? FormatIdOf(measured, formats, sourceFormats) : 0;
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

    private void WritePages(PivotTable table, PivotSheetGeometry geometry, Worksheet destination, StyleCatalog styles, int headerStyle, PivotLabels labels, IReadOnlyDictionary<int, int>? sourceFormats)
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
            var address = new CellAddress(row, geometry.Origin.Column + 1);
            destination.SetValue(address, shown);
            if (ItemFormatOf(page.Field, shown, sourceFormats) is var format and not 0)
                destination.SetStyle(address, styles.Intern(CellStyle.Default with { NumberFormatId = format }));
        }
    }

    private string Captioned(string text, string? caption) =>
        caption is not { Length: > 0 } ? text : text.Length == 0 ? caption : $"{text} · {caption}";

    private void WriteItem(Worksheet destination, CellAddress address, PivotNode node, int depth, PivotTable table, IReadOnlyList<PivotField> fields, StyleCatalog styles, PivotLabels labels, IReadOnlyDictionary<int, int>? sourceFormats)
    {
        if (node.IsValueLevel(depth))
        {
            if (table.ValueOf(node) is { } measure) destination.SetValue(address, CellValue.Text(labels.ValueCaptionOf(measure)));
            return;
        }
        var key = node.Path[node.FieldLevelAt(depth)];
        var field = FieldAt(fields, node.FieldLevelAt(depth));
        var value = _items.Value(key, field, labels);
        destination.SetValue(address, value);
        if (ItemFormatOf(field, value, sourceFormats) is var format and not 0)
            destination.SetStyle(address, styles.Intern(CellStyle.Default with { NumberFormatId = format }));
    }

    private readonly PivotItemCells _items = new();

    private const int PercentFormatId = 10;

    private readonly IReadOnlySet<ValueDisplayMode> _percentModes = new HashSet<ValueDisplayMode>
    {
        ValueDisplayMode.PercentOfTotal, ValueDisplayMode.PercentOfRow, ValueDisplayMode.PercentOfColumn,
        ValueDisplayMode.PercentOfParent, ValueDisplayMode.PercentOfParentRow, ValueDisplayMode.PercentOfParentColumn, ValueDisplayMode.PercentDifferenceFrom, ValueDisplayMode.PercentRunningTotal,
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
        if (field.IsCalculated || !_sourceShaped.Contains(field.Aggregation) || !_sourceShapedModes.Contains(field.DisplayMode)
            || sourceFormats is null || !sourceFormats.TryGetValue(field.SourceColumnIndex, out var source)) return 0;
        return field.Aggregation == PivotAggregation.Sum && IsDateFormat(formats, source) ? 0 : source;
    }

    private bool IsDateFormat(NumberFormatCatalog? formats, int id) =>
        formats is not null && formats.Get(id).Sections.Any(section => section.ValueKind == FormatValueKind.DateTime);

    private int ItemFormatOf(PivotField? field, CellValue item, IReadOnlyDictionary<int, int>? sourceFormats) =>
        field is { IsGrouped: false } && item.Kind == ValueKind.Number && sourceFormats is not null
            ? sourceFormats.GetValueOrDefault(field.SourceColumnIndex)
            : 0;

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
        if (field is { DateGrouping: not DateGrouping.None, GroupBounds: not null } && key.Length > 1 && key[0] is '<' or '>'
            && DateTime.TryParseExact(key[1..], "yyyy-MM-dd", System.Globalization.CultureInfo.InvariantCulture, System.Globalization.DateTimeStyles.None, out var bound))
            return key[0] + bound.ToString("d", culture);
        if (field.DatePartOnly) return PartLabel(key, field.DateGrouping, labels, culture);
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

    private string? PartLabel(string key, DateGrouping grouping, PivotLabels labels, System.Globalization.CultureInfo culture)
    {
        var invariant = System.Globalization.CultureInfo.InvariantCulture;
        return grouping switch
        {
            DateGrouping.Quarters when key.Length == 2 && key[0] == 'T' => string.Format(culture, labels.QuarterPart, key[1]),
            DateGrouping.Months when int.TryParse(key, System.Globalization.NumberStyles.Integer, invariant, out var month) && month is >= 1 and <= 12
                => culture.DateTimeFormat.GetAbbreviatedMonthName(month),
            DateGrouping.Days when DateTime.TryParseExact("2000-" + key, "yyyy-MM-dd", invariant, System.Globalization.DateTimeStyles.None, out var day)
                => day.ToString("d MMM", culture),
            DateGrouping.Hours when key.Length == 2 => key + ":00",
            DateGrouping.Minutes or DateGrouping.Seconds when key.Length == 2 => ":" + key,
            _ => null,
        };
    }
}

