using System.Globalization;
using System.Text;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

using TableRow = PulseOffice.Documents.Blocks.TableRow;
using TableCell = PulseOffice.Documents.Blocks.TableCell;

internal sealed class OdtTableReader(OdtMeasure measure, OdtStyleNames names, OdtVocabulary vocabulary, OdtBorders borders, OdtTableFormulas formulas, OdtCellNumbers numbers, ITableGridRepair repair, OdtCellDirections directions) : OdtXml
{
    public TableBlock Read(XElement element, OdtReadContext context, OdtBlockReader blocks)
    {
        var id = context.Id(element, "tbl");
        var columns = new List<Twip>();
        var relative = new List<double>();
        foreach (var column in element.Elements(Table + "table-column").Concat(element.Elements(Table + "table-columns").Elements(Table + "table-column"))
            .Concat(element.Elements(Table + "table-header-columns").Elements(Table + "table-column")))
        {
            var repeat = Math.Clamp(measure.Integer((string?)column.Attribute(Table + "number-columns-repeated")) ?? 1, 1, 1024);
            var properties = context.Automatic.Find("table-column", (string?)column.Attribute(Table + "style-name"))?.Element(Style + "table-column-properties");
            var width = measure.Twips((string?)properties?.Attribute(Style + "column-width"));
            var share = double.TryParse(((string?)properties?.Attribute(Style + "rel-column-width"))?.TrimEnd('*'), NumberStyles.Float, CultureInfo.InvariantCulture, out var rel) ? rel : 0;
            for (var i = 0; i < repeat && columns.Count < 1024; i++)
            {
                columns.Add(width ?? Twip.Zero);
                relative.Add(share);
            }
        }

        var header = new List<TableRow>();
        var body = new List<TableRow>();
        Rows(element, context, blocks, header, body, inHeader: false);

        var count = Math.Max(columns.Count, header.Concat(body).Select(row => row.Cells.Count).DefaultIfEmpty(0).Max());
        var tableStyle = context.Automatic.Find("table", (string?)element.Attribute(Table + "style-name"));
        var tableWidth = measure.Twips((string?)tableStyle?.Element(Style + "table-properties")?.Attribute(Style + "width"));
        while (columns.Count < count) columns.Add(Twip.Zero);
        while (relative.Count < columns.Count) relative.Add(0);
        if (columns.Any(c => c.Value == 0))
        {
            var missing = Enumerable.Range(0, columns.Count).Where(i => columns[i].Value == 0).ToList();
            var available = Math.Max(0, (tableWidth ?? TextWidth(context)).Value - columns.Sum(c => c.Value));
            if (available == 0) available = TextWidth(context).Value / columns.Count * missing.Count;
            var total = missing.All(i => relative[i] > 0) ? missing.Sum(i => relative[i]) : 0;
            foreach (var i in missing)
                columns[i] = new Twip(Math.Max(1, total > 0 ? (int)Math.Round(available * relative[i] / total) : available / missing.Count));
        }
        var styleName = tableStyle is null
            ? (string?)element.Attribute(Table + "style-name") is { } named ? context.StyleNames.Resolve(named) : null
            : (string?)tableStyle.Attribute(Style + "parent-style-name") is { } parent ? context.StyleNames.Resolve(parent) : null;

        var table = new TableBlock(id, header.Concat(body), columns)
        {
            Name = (string?)element.Attribute(Pt + "unnamed") == "true" ? null : (string?)element.Attribute(Table + "name"),
            StyleName = styleName ?? ((string?)element.Attribute(Table + "template-name") is { Length: > 0 } template ? context.StyleNames.Resolve(template) : null),
            HeaderRows = header.Count,
            RepeatHeaderRows = (string?)element.Attribute(Pt + "repeat-header") != "false",
            Banding = new PulseOffice.Document.Tables.TableBanding
            {
                BandedRows = (string?)element.Attribute(Table + "use-banding-rows-styles") != "false",
                BandedColumns = (string?)element.Attribute(Table + "use-banding-columns-styles") == "true",
                FirstColumn = (string?)element.Attribute(Table + "use-first-column-styles") == "true",
                LastColumn = (string?)element.Attribute(Table + "use-last-column-styles") == "true",
                LastRow = (string?)element.Attribute(Table + "use-last-row-styles") == "true",
            },
            Direct = Padding(element, context),
            PageStyleName = (string?)tableStyle?.Attribute(Style + "master-page-name") is { Length: > 0 } master ? context.PageNames.Resolve(master) : null,
            PageBreakBefore = (string?)tableStyle?.Element(Style + "table-properties")?.Attribute(Fo + "break-before") == "page",
            Alignment = Alignment(tableStyle?.Element(Style + "table-properties")),
            Indent = Indent(tableStyle?.Element(Style + "table-properties")),
            WidthPercent = RelativeWidth(tableStyle?.Element(Style + "table-properties")),
            AutoWidth = (string?)element.Attribute(Pt + "auto-width") == "true",
            KeepWithNext = (string?)tableStyle?.Element(Style + "table-properties")?.Attribute(Fo + "keep-with-next") == "always",
            AllowSplit = (string?)tableStyle?.Element(Style + "table-properties")?.Attribute(Style + "may-break-between-rows") != "false",
        };
        Unpadded(table);
        repair.Repair(context.Document, table);
        return table;
    }

    private double? RelativeWidth(XElement? properties) =>
        ((string?)properties?.Attribute(Style + "rel-width"))?.Trim() is { } text && text.EndsWith('%')
        && double.TryParse(text.TrimEnd('%'), NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) && percent > 0
            ? Math.Clamp(percent, 1, 1000)
            : (string?)properties?.Attribute(Table + "align") == "margins" ? 100 : null;

    private TableAlignment Alignment(XElement? properties) => (string?)properties?.Attribute(Table + "align") switch
    {
        "center" => TableAlignment.Center,
        "right" => TableAlignment.Right,
        _ => TableAlignment.Left,
    };

    private Twip Indent(XElement? properties)
    {
        if (Alignment(properties) != TableAlignment.Left) return Twip.Zero;
        return measure.Twips((string?)properties?.Attribute(Fo + "margin-left")) ?? Twip.Zero;
    }

    private TableProperties Padding(XElement table, OdtReadContext context)
    {
        var first = OwnRows(table).SelectMany(row => row.Elements(Table + "table-cell")).FirstOrDefault(cell => !Inherited(cell).Contains(OdtTableWriter.OwnPadding));
        if (first is null) return TableProperties.None;
        if (Inherited(first).Contains("padding")) return TableProperties.None;
        var properties = context.Automatic.Find("table-cell", (string?)first.Attribute(Table + "style-name"))?.Element(Style + "table-cell-properties");
        var all = measure.Points((string?)properties?.Attribute(Fo + "padding"));
        return new TableProperties
        {
            CellPadding = measure.Points((string?)properties?.Attribute(Fo + "padding-left")) ?? all ?? 0,
            VerticalCellPadding = measure.Points((string?)properties?.Attribute(Fo + "padding-top")) ?? all ?? 0,
            EndCellPadding = measure.Points((string?)properties?.Attribute(Fo + "padding-right")) ?? all ?? 0,
            BottomCellPadding = measure.Points((string?)properties?.Attribute(Fo + "padding-bottom")) ?? all ?? 0,
        };
    }

    private string[] Inherited(XElement cell) =>
        ((string?)cell.Attribute(Pt + "from-table-style") ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries);

    private CellPadding? CellPadding(XElement? properties)
    {
        if (properties is null) return null;
        var all = measure.Points((string?)properties.Attribute(Fo + "padding"));
        var top = measure.Points((string?)properties.Attribute(Fo + "padding-top")) ?? all;
        var bottom = measure.Points((string?)properties.Attribute(Fo + "padding-bottom")) ?? all;
        var left = measure.Points((string?)properties.Attribute(Fo + "padding-left")) ?? all;
        var right = measure.Points((string?)properties.Attribute(Fo + "padding-right")) ?? all;
        if (top is null && bottom is null && left is null && right is null) return null;
        return new CellPadding(Math.Max(0, top ?? 0), Math.Max(0, bottom ?? 0), Math.Max(0, left ?? 0), Math.Max(0, right ?? 0));
    }

    private void Unpadded(TableBlock table)
    {
        if (table.Direct.CellPadding is null || table.Direct.VerticalCellPadding is null) return;
        var shared = table.Direct.DefaultCellPadding(0);
        foreach (var cell in table.Rows.SelectMany(row => row.Cells))
            if (cell.Padding is { } own && Same(own, shared)) cell.Padding = null;
    }

    private bool Same(CellPadding one, CellPadding other) =>
        Math.Abs(one.Top - other.Top) < 0.01 && Math.Abs(one.Bottom - other.Bottom) < 0.01 && Math.Abs(one.Left - other.Left) < 0.01 && Math.Abs(one.Right - other.Right) < 0.01;

    private IEnumerable<XElement> OwnRows(XElement container)
    {
        foreach (var child in container.Elements())
        {
            if (child.Name == Table + "table-row") yield return child;
            else if (child.Name == Table + "table-header-rows" || child.Name == Table + "table-rows" || child.Name == Table + "table-row-group")
                foreach (var row in OwnRows(child)) yield return row;
        }
    }

    private Twip TextWidth(OdtReadContext context)
    {
        var page = context.Document.Styles.Page.Find(context.Document.InitialPageStyle) ?? context.Document.Styles.Page.Find(PulseOffice.Documents.Styles.DefaultStyleNames.Standard);
        return page is null ? Twip.FromCentimeters(17) : page.Width - page.Margins.Left - page.Margins.Right;
    }

    private void Rows(XElement container, OdtReadContext context, OdtBlockReader blocks, List<TableRow> header, List<TableRow> body, bool inHeader)
    {
        foreach (var child in container.Elements())
        {
            if (child.Name == Table + "table-header-rows") Rows(child, context, blocks, header, body, inHeader: true);
            else if (child.Name == Table + "table-rows" || child.Name == Table + "table-row-group") Rows(child, context, blocks, header, body, inHeader);
            else if (child.Name == Table + "table-row")
            {
                var repeat = Math.Clamp(measure.Integer((string?)child.Attribute(Table + "number-rows-repeated")) ?? 1, 1, 1024);
                var rows = inHeader ? header : body;
                var first = Row(child, context, blocks);
                rows.Add(first);
                for (var i = 1; i < repeat && context.TakeRepetition(Math.Max(1, first.Cells.Count)); i++) rows.Add(Row(child, context, blocks));
            }
        }
    }

    private TableRow Row(XElement element, OdtReadContext context, OdtBlockReader blocks)
    {
        var cells = new List<TableCell>();
        foreach (var cell in element.Elements())
        {
            if (cell.Name != Table + "table-cell" && cell.Name != Table + "covered-table-cell") continue;
            var repeat = Math.Clamp(measure.Integer((string?)cell.Attribute(Table + "number-columns-repeated")) ?? 1, 1, 1024);
            for (var i = 0; i < repeat && cells.Count < 1024 && (i == 0 || context.TakeRepetition(1)); i++) cells.Add(Cell(cell, context, blocks));
        }

        var properties = context.Automatic.Find("table-row", (string?)element.Attribute(Table + "style-name"))?.Element(Style + "table-row-properties");
        var exact = measure.Twips((string?)properties?.Attribute(Style + "row-height"));
        var minimum = measure.Twips((string?)properties?.Attribute(Style + "min-row-height"));
        return new TableRow(cells)
        {
            Height = exact ?? minimum,
            MinimumHeight = exact is null,
            AllowBreakAcrossPages = (string?)properties?.Attribute(Fo + "keep-together") != "always",
            ChangeId = (string?)element.Attribute(Pt + "change-id") is { } change && context.Document.Changes.Find(change) is Insertion or Deletion ? change : null,
        };
    }

    private TableCell Cell(XElement element, OdtReadContext context, OdtBlockReader blocks)
    {
        var cell = new TableCell(new BlockContainer(blocks.Read(element, context)))
        {
            ChangeId = (string?)element.Attribute(Pt + "change-id") is { } change && context.Document.Changes.Find(change) is Insertion or Deletion ? change : null,
        };
        if (element.Name == Table + "covered-table-cell")
        {
            cell.Covered = true;
            return cell;
        }

        cell.ColumnSpan = Math.Clamp(measure.Integer((string?)element.Attribute(Table + "number-columns-spanned")) ?? 1, 1, 1024);
        cell.RowSpan = Math.Clamp(measure.Integer((string?)element.Attribute(Table + "number-rows-spanned")) ?? 1, 1, 1024);
        var styleName = (string?)element.Attribute(Table + "style-name");
        var style = context.Automatic.Find("table-cell", styleName);
        var properties = style?.Element(Style + "table-cell-properties");
        var inherited = Inherited(element);
        var ours = element.Attribute(Pt + "from-table-style") is not null;
        if (!ours || inherited.Contains(OdtTableWriter.OwnPadding)) cell.Padding = CellPadding(properties);
        cell.TextDirection = directions.Read(properties);
        if (!inherited.Contains("background")) cell.Background = measure.Color((string?)properties?.Attribute(Fo + "background-color"));
        if (!inherited.Contains("borders") && properties is not null && borders.Read(properties) is { } lines)
            cell.Borders = new PulseOffice.Text.Rich.BoxBorders { Top = lines.Top, Bottom = lines.Bottom, Left = lines.Left, Right = lines.Right };
        if (inherited.Contains("ink")) Uninked(cell, element);
        cell.Formula = (string?)element.Attribute(Pt + "formula")
            ?? formulas.Read((string?)element.Attribute(Table + "formula"))
            ?? formulas.Read((string?)element.Descendants(Text + "table-formula").FirstOrDefault()?.Attribute(Text + "formula"));
        cell.VerticalAlign = vocabulary.VerticalAlign.Value((string?)properties?.Attribute(Style + "vertical-align"));
        cell.Protected = (string?)element.Attribute(Table + "protected") == "true";
        cell.NumberFormat = numbers.Read(context.Automatic.Find(OdtAutomaticStyles.DataFamily, (string?)style?.Attribute(Style + "data-style-name")));
        cell.StyleName = style is null
            ? styleName is null ? null : names.Decode(styleName)
            : (string?)style.Attribute(Style + "parent-style-name") is { } parent ? context.StyleNames.Resolve(parent) : null;
        return cell;
    }

    private void Uninked(TableCell cell, XElement element)
    {
        var ink = measure.Color((string?)element.Attribute(Pt + "header-ink"));
        var bold = (string?)element.Attribute(Pt + "header-bold") == "true";
        var italic = (string?)element.Attribute(Pt + "region-italic") == "true";
        var font = (string?)element.Attribute(Pt + "region-font");
        var size = measure.Points((string?)element.Attribute(Pt + "region-font-size"));
        foreach (var paragraph in cell.Content.Blocks.OfType<ParagraphBlock>())
        {
            if (paragraph.Content.Runs.Count == 0) continue;
            paragraph.Content = paragraph.Content.WithRuns([.. paragraph.Content.Runs.Select(run => run with
            {
                Color = ink is not null && run.Color == ink ? null : run.Color,
                Bold = !bold && run.Bold,
                Italic = !italic && run.Italic,
                Font = font is not null && run.Font == font ? null : run.Font,
                FontSize = size is { } points && run.FontSize is { } own && Math.Abs(own - points) < 0.01 ? null : run.FontSize,
            })]);
        }
    }
}

internal sealed class OdtSectionReader(OdtColumnsCodec columns, OdtIndexCodec indexes, OdtMeasure measure) : OdtXml
{
    private PulseOffice.Foundation.Units.Twip Indent(XElement? properties, string side) =>
        measure.Twips((string?)properties?.Attribute(Fo + side)) is { Value: > 0 and < 1440 * 50 } indent ? indent : PulseOffice.Foundation.Units.Twip.Zero;

    public bool HandlesIndex(XName name) => indexes.Handles(name);

    public SectionBlock ReadIndex(XElement element, OdtReadContext context, OdtBlockReader blocks)
    {
        var id = context.Id(element, "sec");
        var properties = context.Automatic.Find("section", (string?)element.Attribute(Text + "style-name"))?.Element(Style + "section-properties");
        var content = new List<Block>();
        foreach (var child in indexes.BodyElements(element)) blocks.Read(child, context, null, content);
        if (content.Count == 0) content.Add(new ParagraphBlock(context.Document.NextId("p"), string.Empty, DefaultStyleNames.Standard));
        return new SectionBlock(id, (string?)element.Attribute(Text + "name") ?? id, new BlockContainer(content))
        {
            Columns = columns.Read(properties),
            Background = measure.Color((string?)properties?.Attribute(Fo + "background-color")),
            Protected = (string?)element.Attribute(Text + "protected") == "true",
            Index = indexes.Read(element, context.StyleNames.Resolve),
        };
    }

    private byte[]? Key(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        try
        {
            return Convert.FromBase64String(text.Trim());
        }
        catch (FormatException)
        {
            return null;
        }
    }

    private Block? Leading(BlockContainer content) =>
        content.Blocks.FirstOrDefault() is SectionBlock nested ? Leading(nested.Content) : content.Blocks.FirstOrDefault();

    public SectionColumns PageColumns(XElement element, OdtReadContext context) =>
        columns.Read(context.Automatic.Find("section", (string?)element.Attribute(Text + "style-name"))?.Element(Style + "section-properties")) with { BalancedBeforeSection = true };

    public SectionBlock Read(XElement element, OdtReadContext context, OdtBlockReader blocks)
    {
        var id = context.Id(element, "sec");
        var properties = context.Automatic.Find("section", (string?)element.Attribute(Text + "style-name"))?.Element(Style + "section-properties");
        var display = (string?)element.Attribute(Text + "display");
        var content = new BlockContainer(blocks.Read(element, context));
        if ((string?)element.Attribute(Pt + "next-column-break") == "written" && Leading(content) is ParagraphBlock { Content.ColumnBreakBefore: true } first)
            first.Content = first.Content with { ColumnBreakBefore = null };
        return new SectionBlock(id, (string?)element.Attribute(Text + "name") ?? id, content)
        {
            Columns = columns.Read(properties),
            Protected = (string?)element.Attribute(Text + "protected") == "true",
            ProtectionKey = Key((string?)element.Attribute(Text + "protection-key")),
            Hidden = display == "none",
            CollectsEndnotes = properties?.Elements(Text + "notes-configuration").Any(configuration => (string?)configuration.Attribute(Text + "note-class") == "endnote") == true,
            Condition = (string?)element.Attribute(Text + "condition"),
            StartsInNextColumn = (string?)element.Attribute(Pt + "starts-in-next-column") == "true",
            IndentLeft = Indent(properties, "margin-left"),
            IndentRight = Indent(properties, "margin-right"),
            Background = measure.Color((string?)properties?.Attribute(Fo + "background-color")),
            LinkedFile = (string?)element.Element(Text + "section-source")?.Attribute(Xlink + "href") is { } source ? new LinkedFiles().FromPackageHref(source) : null,
        };
    }
}
