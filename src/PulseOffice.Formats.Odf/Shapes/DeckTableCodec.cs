using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;

namespace PulseOffice.Formats.Odf;

public sealed record OdfTableStyles(
    IReadOnlyDictionary<string, CellVerticalAlign> CellAligns,
    IReadOnlyDictionary<string, double> ColumnWidths,
    IReadOnlyDictionary<string, double> RowHeights,
    IReadOnlyDictionary<string, XElement>? FrameStyles = null,
    IReadOnlyDictionary<string, XElement>? CellStyles = null,
    IReadOnlyDictionary<string, XElement>? TextStyles = null);

internal sealed class DeckTableCodec(IOdfParagraphText paragraphs) : DeckObjectCodec
{
    private readonly OdfTableCellLooks _looks = new();

    private readonly OdfTableCellLayout _layout = new();

    private readonly OdfTableCellRuns _runs = new(paragraphs);

    private readonly OdfDeckGridTemplates _grids = new(new TableGridLook());

    private readonly OptimalColumnSizing _optimal = new(new PulseOffice.Document.Tables.ColumnWidths());

    private readonly TableNumberColumns _numberColumns = new();

    private readonly OdfRangeLinkCodec _rangeLinks = new();

    private readonly OdfTableFontSize _sizes = new();

    private static readonly XNamespace Office = OdfPackage.Namespaces.Office;

    private static readonly XNamespace PulseTable = "urn:pulseoffice:table";

    private XElement Sized(XElement row, DataTableObject table, string prefix, int displayed, XElement automaticStyles)
    {
        var name = $"{prefix}_r{displayed}";
        automaticStyles.Add(SizeStyle(name, "table-row", "table-row-properties", "row-height",
            string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{TableMetrics.RowHeight(table, displayed):0.##}pt")));
        row.SetAttributeValue(Table + "style-name", name);
        return row;
    }

    private XElement SizeStyle(string name, string family, string properties, string attribute, string value) =>
        new(Style + "style",
            new XAttribute(Style + "name", name),
            new XAttribute(Style + "family", family),
            new XElement(Style + properties, new XAttribute(Style + attribute, value)));

    private string Centimetres(double value) =>
        string.Create(System.Globalization.CultureInfo.InvariantCulture, $"{value:0.###}cm");

    private TableLayout ReadLayout(XElement table, IReadOnlyList<XElement> rows, OdfTableStyles styles)
    {
        var widths = table.Descendants(Table + "table-column")
            .SelectMany(column => Enumerable.Repeat(
                (string?)column.Attribute(Table + "style-name") is { } n && styles.ColumnWidths.TryGetValue(n, out var w) ? w : 0,
                Count(column, Table + "number-columns-repeated")))
            .Take(MostColumns)
            .ToList();
        var heights = rows
            .Select(row => (string?)row.Attribute(Table + "style-name") is { } n && styles.RowHeights.TryGetValue(n, out var h) ? h : 0)
            .ToList();

        var total = widths.Sum();
        return new TableLayout
        {
            ColumnFractions = widths.Count > 0 && widths.All(w => w > 0) ? [.. widths.Select(w => w / total)] : [],
            RowHeights = heights.Count > 0 && heights.All(h => h > 0) ? heights : [],
        };
    }

    public XElement Build(ObjectElement element, DataTableObject table, XElement automaticStyles) =>
        Build(element, table, automaticStyles, null);

    public XElement Build(ObjectElement element, DataTableObject table, XElement automaticStyles, OdfTableTemplateSink? templates)
    {
        var snapshot = table.Snapshot;
        var columns = Math.Max(1, snapshot.Columns.Count);

        var prefix = "tva_" + new string([.. element.Id.Select(ch => char.IsLetterOrDigit(ch) ? ch : '_')]);
        var body = new XElement(Table + "table", TemplateFlags(table.Style));
        if (templates is not null && table.Style.Grid && !table.Style.OwnLook)
            body.SetAttributeValue(Table + "template-name", _grids.Name(table.Style, templates));

        var fractions = table.Layout.ColumnFractions.Count == snapshot.Columns.Count && snapshot.Columns.Count > 0
            ? table.Layout.ColumnFractions
            : _optimal.Apply(table).ColumnFractions;
        var widthCm = element.Bounds.Width.Value / PulseOffice.Foundation.Units.Twip.PerCentimeter;
        for (var column = 0; column < columns; column++)
        {
            var fraction = column < fractions.Count ? fractions[column] : 1.0 / columns;
            var name = $"{prefix}_c{column}";
            automaticStyles.Add(SizeStyle(name, "table-column", "table-column-properties", "column-width",
                Centimetres(fraction * widthCm)));
            body.Add(new XElement(Table + "table-column", new XAttribute(Table + "style-name", name)));
        }

        var displayed = 0;
        var index = new TableCellIndex(table);
        if (table.Style.HeaderRow && snapshot.Columns.Count > 0)
            body.Add(Sized(BodyRow([.. snapshot.Columns.Select(column => (object?)column.Name)], TableCellFormat.HeaderRow, columns, table, index, prefix, automaticStyles),
                table, prefix, displayed++, automaticStyles));

        for (var row = 0; row < snapshot.Rows.Count; row++)
            body.Add(Sized(BodyRow(snapshot.Rows[row], row, columns, table, index, prefix, automaticStyles),
                table, prefix, displayed++, automaticStyles));

        _sizes.Write(body, table.Style.FontSize, $"{prefix}_fs", automaticStyles);

        var frameStyle = $"{prefix}_g";
        automaticStyles.Add(new XElement(Style + "style",
            new XAttribute(Style + "name", frameStyle),
            new XAttribute(Style + "family", "graphic"),
            new XElement(Style + "graphic-properties", TemplateFlags(table.Style))));
        var frame = Placed(Draw + "frame", element, body);
        frame.SetAttributeValue(Draw + "style-name", frameStyle);
        return frame;
    }

    public ObjectElement? Read(XElement frame, string id, OdfTableStyles styles)
    {
        var cellAligns = styles.CellAligns;
        var tableElement = frame.Element(Table + "table");
        if (tableElement is null) return null;
        var rows = ExpandedRows(tableElement).Take(MostRows).ToList();
        if (rows.Count == 0) return null;

        var settings = (string?)frame.Attribute(Draw + "style-name") is { } frameStyleName && styles.FrameStyles?.GetValueOrDefault(frameStyleName) is { } frameStyle
            ? frameStyle.Element(Style + "graphic-properties")
            : null;
        var header = HasHeader(settings, tableElement);
        var width = rows.Max(row => ExpandedCells(row).Count());
        rows = rows.Take(Math.Max(1, MostCells / Math.Max(1, width))).ToList();
        var columns = header
            ? ExpandedCells(rows[0]).Select(cell => new DataColumn(paragraphs.Read(cell), DataValueKind.Text)).ToList()
            : [.. Enumerable.Range(0, width).Select(_ => new DataColumn(string.Empty, DataValueKind.Text))];
        while (columns.Count < width) columns.Add(new DataColumn(string.Empty, DataValueKind.Text));
        var dataRows = new List<IReadOnlyList<object?>>();
        var merges = new List<TableMerge>();
        var formats = new List<TableCellFormat>();
        var looks = new List<TableCellFormat>();
        var texts = new List<TableCellText>();
        var numbers = new List<TableCellNumber>();
        string? StyleOf(XElement cell, XElement row) =>
            (string?)cell.Attribute(Table + "style-name") ?? (string?)row.Attribute(Table + "default-cell-style-name");
        TableCellLook? LookOf(XElement cell, XElement row) =>
            StyleOf(cell, row) is { } name && styles.CellStyles?.GetValueOrDefault(name) is { } style ? _looks.Read(style) : null;
        CellVerticalAlign? AlignOf(XElement cell, XElement row) =>
            StyleOf(cell, row) is { } styleName && cellAligns.TryGetValue(styleName, out var found) ? found : null;
        TableCellFormat Laid(TableCellFormat format, XElement cell, XElement row) =>
            _layout.Read(format, StyleOf(cell, row) is { } styleName ? styles.CellStyles?.GetValueOrDefault(styleName) : null);
        if (header)
            foreach (var (cell, column) in ExpandedCells(rows[0]).Select((element, index) => (element, index)))
            {
                if (cell.Name == Table + "table-cell" && Spans(cell) is var (rowSpan, columnSpan) && (columnSpan > 1 || rowSpan > 1))
                    merges.Add(new TableMerge(TableCellFormat.HeaderRow, column, rowSpan, columnSpan));
                if (cell.Name == Table + "table-cell" && _runs.Read(cell, TableCellFormat.HeaderRow, column, styles.TextStyles) is { } headerText) texts.Add(headerText);
                var align = AlignOf(cell, rows[0]);
                var laid = Laid(new TableCellFormat(TableCellFormat.HeaderRow, column, align ?? CellVerticalAlign.Top), cell, rows[0]);
                if (align is not null || laid.HasLayout) formats.Add(laid);
                if (LookOf(cell, rows[0]) is { } look) looks.Add(laid with { Look = look });
            }

        foreach (var (rowElement, row) in rows.Skip(header ? 1 : 0).Select((element, index) => (element, index)))
        {
            var values = new List<object?>();
            var column = 0;
            foreach (var cell in ExpandedCells(rowElement))
            {
                if (cell.Name == Table + "table-cell")
                {
                    var shown = paragraphs.Read(cell);
                    values.Add(shown);
                    if (NumberOf(cell, row, column, shown) is { } number) numbers.Add(number);
                    if (_runs.Read(cell, row, column, styles.TextStyles) is { } richText) texts.Add(richText);
                    var (rowSpan, columnSpan) = Spans(cell);
                    if (columnSpan > 1 || rowSpan > 1) merges.Add(new TableMerge(row, column, rowSpan, columnSpan));
                    var align = AlignOf(cell, rowElement);
                    var laid = Laid(new TableCellFormat(row, column, align ?? CellVerticalAlign.Top), cell, rowElement);
                    if (align is not null || laid.HasLayout) formats.Add(laid);
                    if (LookOf(cell, rowElement) is { } look) looks.Add(laid with { Look = look });
                }
                else
                {
                    values.Add(string.Empty);
                }
                column++;
            }
            dataRows.Add(values);
        }

        return new ObjectElement
        {
            Id = id,
            Bounds = Bounds(frame),
            Content = _numberColumns.Settled(new DataTableObject
            {
                Id = id,
                Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
                Snapshot = new DataSnapshot { Columns = columns, Rows = dataRows },
                Style = new DataTableStyle
                {
                    HeaderRow = header,
                    FontSize = _sizes.Read(tableElement, styles.TextStyles),
                    BandedRows = TemplateFlag(settings, tableElement, "use-banding-rows-styles"),
                    BandedColumns = TemplateFlag(settings, tableElement, "use-banding-columns-styles"),
                    FirstColumn = TemplateFlag(settings, tableElement, "use-first-column-styles"),
                    LastColumn = TemplateFlag(settings, tableElement, "use-last-column-styles"),
                    LastRow = TemplateFlag(settings, tableElement, "use-last-row-styles"),
                    OwnLook = looks.Count > 0,
                    Grid = looks.Count == 0,
                    AccentHex = looks.Count == 0 ? _grids.Accent((string?)tableElement.Attribute(Table + "template-name")) : null,
                },
                Merges = merges,
                CellFormats = looks.Count > 0 ? looks : formats,
                CellTexts = texts,
                Layout = ReadLayout(tableElement, rows, styles),
            }, numbers) with { RangeLink = _rangeLinks.FromAttributes(frame) },
        };
    }

    private TableCellNumber? NumberOf(XElement cell, int row, int column, string shown) =>
        (string?)cell.Attribute(Office + "value-type") is "float" or "currency" or "percentage"
        && double.TryParse((string?)cell.Attribute(Office + "value"), NumberStyles.Float, CultureInfo.InvariantCulture, out var value)
        && double.IsFinite(value)
            ? new TableCellNumber(row, column, value, (string?)cell.Attribute(PulseTable + "number-format"), shown)
            : null;

    private void Valued(XElement cell, object? value, TableCellNumber? number)
    {
        if (value is not (double or float or decimal or int or long or short or byte)) return;
        var amount = Convert.ToDouble(value, CultureInfo.InvariantCulture);
        if (!double.IsFinite(amount)) return;
        cell.SetAttributeValue(Office + "value-type", "float");
        cell.SetAttributeValue(Office + "value", amount.ToString("R", CultureInfo.InvariantCulture));
        if (number?.FormatCode is { Length: > 0 } code) cell.SetAttributeValue(PulseTable + "number-format", code);
    }

    private const int MaxRepeat = 1000;

    private const int MostRows = ImportedTableLimits.SlideTableRows;

    private const int MostColumns = ImportedTableLimits.SlideTableColumns;

    private const int MostCells = ImportedTableLimits.SlideTableCells;

    private int Count(XElement element, XName attribute) =>
        int.TryParse((string?)element.Attribute(attribute), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? Math.Clamp(value, 1, MaxRepeat) : 1;

    private (int Rows, int Columns) Spans(XElement cell) =>
        (Count(cell, Table + "number-rows-spanned"),
         Count(cell, Table + "number-columns-spanned"));

    private IEnumerable<XAttribute> TemplateFlags(DataTableStyle style)
    {
        yield return Flag("use-first-row-styles", style.HeaderRow);
        yield return Flag("use-banding-rows-styles", style.BandedRows);
        if (style.BandedColumns) yield return Flag("use-banding-columns-styles", true);
        if (style.FirstColumn) yield return Flag("use-first-column-styles", true);
        if (style.LastColumn) yield return Flag("use-last-column-styles", true);
        if (style.LastRow) yield return Flag("use-last-row-styles", true);
    }

    private XAttribute Flag(string name, bool value) => new(Table + name, value ? "true" : "false");

    private bool TemplateFlag(XElement? settings, XElement table, string name) =>
        (string?)(settings?.Attribute(Table + name) ?? table.Attribute(Table + name)) == "true";

    private bool HasHeader(XElement? settings, XElement table) =>
        (string?)(settings?.Attribute(Table + "use-first-row-styles") ?? table.Attribute(Table + "use-first-row-styles")) == "true"
        || table.Elements(Table + "table-header-rows").Any();

    private const int MaximumRowGroupDepth = 64;

    private IEnumerable<XElement> ExpandedRows(XElement container, int depth = 0)
    {
        foreach (var child in container.Elements())
        {
            if (child.Name == Table + "table-row")
                for (var i = 0; i < Count(child, Table + "number-rows-repeated"); i++) yield return child;
            else if (depth < MaximumRowGroupDepth
                     && (child.Name == Table + "table-header-rows" || child.Name == Table + "table-rows" || child.Name == Table + "table-row-group"))
                foreach (var row in ExpandedRows(child, depth + 1)) yield return row;
        }
    }

    private IEnumerable<XElement> ExpandedCells(XElement row)
    {
        var emitted = 0;
        foreach (var cell in row.Elements().Where(e => e.Name == Table + "table-cell" || e.Name == Table + "covered-table-cell"))
            for (var i = 0; i < Count(cell, Table + "number-columns-repeated"); i++)
            {
                if (++emitted > MostColumns) yield break;
                yield return cell;
            }
    }

    private XElement Looked(XElement cell, TableCellFormat? format, int row, int column, string prefix, XElement automaticStyles)
    {
        var name = $"{prefix}_l{(row < 0 ? "h" : row.ToString(System.Globalization.CultureInfo.InvariantCulture))}_{column}";
        var style = _looks.Write(name, format?.Look ?? TableCellLook.Plain, format?.VerticalAlign ?? CellVerticalAlign.Top);
        _layout.Write(style.Element(Style + "table-cell-properties")!, format);
        automaticStyles.Add(style);
        cell.SetAttributeValue(Table + "style-name", name);
        if (style.Element(Style + "text-properties") is { HasAttributes: true } characters)
            CarryCharacters(cell, characters, name, automaticStyles);
        return cell;
    }

    private void CarryCharacters(XElement cell, XElement characters, string name, XElement automaticStyles)
    {
        var plain = (XElement?)null;
        foreach (var paragraph in cell.Elements(Text + "p"))
        {
            var own = (string?)paragraph.Attribute(Text + "style-name") is { } styleName
                ? automaticStyles.Elements(Style + "style").FirstOrDefault(candidate => (string?)candidate.Attribute(Style + "name") == styleName)
                : null;
            if (own is not null)
            {
                if (own.Element(Style + "text-properties") is null) own.Add(new XElement(characters));
                continue;
            }
            if (plain is null)
            {
                plain = new XElement(Style + "style",
                    new XAttribute(Style + "name", name + "_p"),
                    new XAttribute(Style + "family", "paragraph"),
                    new XElement(characters));
                automaticStyles.Add(plain);
            }
            paragraph.SetAttributeValue(Text + "style-name", name + "_p");
        }
    }

    private XElement BodyRow(IReadOnlyList<object?> cells, int row, int columns, DataTableObject table, TableCellIndex index, string prefix, XElement automaticStyles)
    {
        var element = new XElement(Table + "table-row");

        for (var column = 0; column < columns; column++)
        {
            if (index.Cover(row, column) is not null)
            {
                element.Add(new XElement(Table + "covered-table-cell"));
                continue;
            }

            var value = column < cells.Count ? cells[column] : null;
            var number = row < 0 ? null : index.Number(row, column, value);
            var text = number?.Shown ?? value?.ToString() ?? string.Empty;
            var cell = new XElement(Table + "table-cell", index.Text(row, column, text) is { } rich
                ? _runs.Write(rich, $"{prefix}_{(row < 0 ? "h" : row.ToString(System.Globalization.CultureInfo.InvariantCulture))}_{column}", automaticStyles).ToList()
                : paragraphs.Paragraphs(text));

            if (row >= 0) Valued(cell, value, number);
            var format = index.Format(row, column);
            var align = format?.VerticalAlign ?? CellVerticalAlign.Top;
            if (table.Style.OwnLook)
                Looked(cell, format, row, column, prefix, automaticStyles);
            else if (align != CellVerticalAlign.Top || format?.HasLayout == true)
            {
                var styleName = $"{prefix}_{(row < 0 ? "h" : row.ToString(System.Globalization.CultureInfo.InvariantCulture))}_{column}";
                var properties = new XElement(Style + "table-cell-properties");
                if (align != CellVerticalAlign.Top)
                    properties.Add(new XAttribute(Style + "vertical-align", align == CellVerticalAlign.Center ? "middle" : "bottom"));
                _layout.Write(properties, format);
                automaticStyles.Add(new XElement(Style + "style",
                    new XAttribute(Style + "name", styleName),
                    new XAttribute(Style + "family", "table-cell"),
                    properties));
                cell.Add(new XAttribute(Table + "style-name", styleName));
            }

            if (index.Origin(row, column) is { } origin)
            {
                if (origin.ColumnSpan > 1) cell.Add(new XAttribute(Table + "number-columns-spanned", origin.ColumnSpan));
                if (origin.RowSpan > 1) cell.Add(new XAttribute(Table + "number-rows-spanned", origin.RowSpan));
            }

            element.Add(cell);
        }
        return element;
    }
}
