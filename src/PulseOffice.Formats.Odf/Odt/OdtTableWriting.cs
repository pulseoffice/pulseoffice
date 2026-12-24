using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Embedding;
using PulseOffice.Document.Forms;
using PulseOffice.Document.Tables;
using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Assets;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

using TableRow = PulseOffice.Documents.Blocks.TableRow;
using TableCell = PulseOffice.Documents.Blocks.TableCell;

internal sealed class OdtTableWriter(OdtMeasure measure, OdtStyleNames names, OdtVocabulary vocabulary, OdtBorders borders, ITableAppearance appearance, OdtTableFormulas formulas, OdtCellNumbers numbers, OdtCellDirections directions) : OdtXml
{
    public const string OwnPadding = "cell-padding";

    public XElement Write(TableBlock table, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var width = new PulseOffice.Foundation.Units.Twip(table.Columns.Sum(column => column.Value));
        var tableStyle = sink.Register("table", table.StyleName is null ? null : names.Encode(table.StyleName),
            [new XElement(Style + "table-properties", new XAttribute(Style + "width", measure.Length(width)),
                table.WidthPercent is { } percent && percent > 0 ? new XAttribute(Style + "rel-width", Math.Clamp(percent, 1, 1000).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%") : null,
                new XAttribute(Table + "align", Align(table.Alignment)),
                table.Alignment == TableAlignment.Left && table.Indent.Value != 0 ? new XAttribute(Fo + "margin-left", measure.Length(table.Indent)) : null,
                table.PageBreakBefore && table.PageStyleName is null ? new XAttribute(Fo + "break-before", "page") : null,
                table.KeepWithNext ? new XAttribute(Fo + "keep-with-next", "always") : null,
                table.AllowSplit ? null : new XAttribute(Style + "may-break-between-rows", "false")),
                table.PageStyleName is { } master ? new XAttribute(Style + "master-page-name", names.Encode(master)) : null], "Tb");

        var element = new XElement(Table + "table",
            new XAttribute(Table + "name", table.Name ?? table.Id),
            table.Name is null ? new XAttribute(Pt + "unnamed", "true") : null,
            table.AutoWidth && table.WidthPercent is null ? new XAttribute(Pt + "auto-width", "true") : null,
            new XAttribute(Table + "style-name", tableStyle),
            new XAttribute(Xml + "id", table.Id),
            table.RepeatHeaderRows ? null : new XAttribute(Pt + "repeat-header", "false"),
            table.StyleName is { } template ? new XAttribute(Table + "template-name", names.Encode(template)) : null,
            table.HeaderRows > 0 ? new XAttribute(Table + "use-first-row-styles", "true") : null,
            new XAttribute(Table + "use-banding-rows-styles", table.Banding.BandedRows ? "true" : "false"),
            table.Banding.BandedColumns ? new XAttribute(Table + "use-banding-columns-styles", "true") : null,
            table.Banding.FirstColumn ? new XAttribute(Table + "use-first-column-styles", "true") : null,
            table.Banding.LastColumn ? new XAttribute(Table + "use-last-column-styles", "true") : null,
            table.Banding.LastRow ? new XAttribute(Table + "use-last-row-styles", "true") : null);

        foreach (var column in table.Columns)
        {
            var columnStyle = sink.Register("table-column", null,
                [new XElement(Style + "table-column-properties", new XAttribute(Style + "column-width", measure.Length(column)),
                    new XAttribute(Style + "rel-column-width", column.Value.ToString(System.Globalization.CultureInfo.InvariantCulture) + "*"))], "Col");
            element.Add(new XElement(Table + "table-column", new XAttribute(Table + "style-name", columnStyle)));
        }

        var look = appearance.Style(session.Document.Styles, table);
        var header = Math.Clamp(table.HeaderRows, 0, table.Rows.Count);
        if (header > 0)
            element.Add(new XElement(Table + "table-header-rows", Enumerable.Range(0, header).Select(r => Row(table, look, r, sink, session, blocks))));
        element.Add(Enumerable.Range(header, table.Rows.Count - header).Select(r => Row(table, look, r, sink, session, blocks)));
        return element;
    }

    private string Align(TableAlignment alignment) => alignment switch
    {
        TableAlignment.Center => "center",
        TableAlignment.Right => "right",
        _ => "left",
    };

    private XElement Row(TableBlock table, TableProperties look, int index, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var row = table.Rows[index];
        var properties = new XElement(Style + "table-row-properties");
        if (row.Height is { } height)
            properties.Add(new XAttribute(Style + (row.MinimumHeight ? "min-row-height" : "row-height"), measure.Length(height)));
        properties.Add(new XAttribute(Fo + "keep-together", row.AllowBreakAcrossPages ? "auto" : "always"));
        var element = new XElement(Table + "table-row", new XAttribute(Table + "style-name", sink.Register("table-row", null, [properties], "Row")));
        if (row.ChangeId is { } change && session.Document.Changes.Find(change) is Insertion or Deletion) element.Add(new XAttribute(Pt + "change-id", change));
        for (var column = 0; column < row.Cells.Count; column++) element.Add(Cell(table, look, index, column, sink, session, blocks));
        return element;
    }

    private XElement Cell(TableBlock table, TableProperties look, int row, int column, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var cell = table.Cell(row, column);
        if (cell.Covered)
        {
            var covered = new XElement(Table + "covered-table-cell", Change(cell, session));
            blocks.Write(covered, cell.Content.Blocks, sink, session);
            return covered;
        }

        var resolved = appearance.Cell(table, look, row, column);
        var inherited = new List<string>();
        var properties = new XElement(Style + "table-cell-properties",
            new XAttribute(Style + "vertical-align", vocabulary.VerticalAlign.Token(cell.VerticalAlign)));
        if (resolved.Background is { } background) properties.Add(new XAttribute(Fo + "background-color", measure.Hex(background)));
        if (resolved.Background is not null && !resolved.OwnBackground) inherited.Add("background");
        var padding = cell.Padding ?? look.DefaultCellPadding(2.8);
        borders.Write(properties, resolved.Borders with { PaddingTop = padding.Top, PaddingBottom = padding.Bottom, PaddingLeft = padding.Left, PaddingRight = padding.Right });
        var own = cell.Padding;
        if (table.Direct is { CellPadding: null, VerticalCellPadding: null, EndCellPadding: null, BottomCellPadding: null }) inherited.Add("padding");
        if (own is not null) inherited.Add(OwnPadding);
        properties.Add(directions.Write(cell.TextDirection));
        if (!resolved.OwnBorders) inherited.Add("borders");
        var content = cell.Content.Blocks;
        if (resolved.StylesText)
        {
            content = [.. content.Select(block => block is ParagraphBlock paragraph ? Inked(paragraph, resolved) : block)];
            inherited.Add("ink");
        }
        var formula = cell.Formula is { } source ? formulas.Write(table, row, column, source, session.Document) : null;
        var data = cell.NumberFormat is { } format ? numbers.Register(sink, format, session.DataStyles, session.Document) : null;
        var values = formula is null && cell.NumberFormat is { } valued ? numbers.Values(cell, valued, session.Document).ToList() : [];
        var element = new XElement(Table + "table-cell",
            new XAttribute(Table + "style-name", sink.Register("table-cell", cell.StyleName is null ? null : names.Encode(cell.StyleName),
                [properties, data is null ? null : new XAttribute(Style + "data-style-name", data)], "Cell")),
            formula is null && values.Count == 0 ? new XAttribute(Office + "value-type", "string") : null,
            values,
            formula,
            cell.Protected ? new XAttribute(Table + "protected", "true") : null,
            cell.ColumnSpan > 1 ? new XAttribute(Table + "number-columns-spanned", cell.ColumnSpan) : null,
            cell.RowSpan > 1 ? new XAttribute(Table + "number-rows-spanned", cell.RowSpan) : null,
            new XAttribute(Pt + "from-table-style", string.Join(' ', inherited)),
            resolved.Ink is { } ink && inherited.Contains("ink") ? new XAttribute(Pt + "header-ink", measure.Hex(ink)) : null,
            resolved.Bold && inherited.Contains("ink") ? new XAttribute(Pt + "header-bold", "true") : null,
            resolved.Italic && inherited.Contains("ink") ? new XAttribute(Pt + "region-italic", "true") : null,
            resolved.Font is { } regionFont && inherited.Contains("ink") ? new XAttribute(Pt + "region-font", regionFont) : null,
            resolved.FontSize is { } regionSize && inherited.Contains("ink") ? new XAttribute(Pt + "region-font-size", measure.Points(regionSize)) : null,
            cell.Formula is null ? null : new XAttribute(Pt + "formula", cell.Formula),
            Change(cell, session));
        blocks.Write(element, content, sink, session);
        return element;
    }

    private XAttribute? Change(TableCell cell, OdtWriteSession session) =>
        cell.ChangeId is { } change && session.Document.Changes.Find(change) is Insertion or Deletion ? new XAttribute(Pt + "change-id", change) : null;

    private ParagraphBlock Inked(ParagraphBlock paragraph, CellAppearance look)
    {
        var content = paragraph.Content;
        var runs = content.Runs.Count == 0 ? [new TextRun(content.Text)] : content.Runs;
        return new ParagraphBlock(paragraph.Id, content.WithRuns([.. runs.Select(run => run with { Bold = run.Bold || look.Bold, Italic = run.Italic || look.Italic, Font = run.Font ?? look.Font, FontSize = run.FontSize ?? look.FontSize, Color = run.Color ?? look.Ink })])) { Marks = paragraph.Marks };
    }
}

internal sealed class OdtTableFormulas(ITableFormulaParser parser, ITableFormulaSyntax writer, ITableFormulaSyntax canonical, ITextCultures cultures) : OdtXml
{
    private sealed class Shape(TableBlock table, int row, int column) : ITableFormulaContext
    {
        public int Row => row;

        public int Column => column;

        public int RowCount => table.Rows.Count;

        public int ColumnCount => table.ColumnCount;

        public double? Value(int r, int c) => null;
    }

    public IReadOnlyList<XAttribute>? Write(TableBlock table, int row, int column, string formula, TextDocument document)
    {
        if (!parser.TryParse(formula, out var node) || node is null) return null;
        var text = string.Concat(table.Cell(row, column).Content.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text)).Trim();
        var value = double.TryParse(text, NumberStyles.Float | NumberStyles.AllowThousands, cultures.For(CellLanguage(table.Cell(row, column)), document.Language), out var parsed) ? parsed : 0;
        return
        [
            new XAttribute(Table + "formula", "ooow:" + writer.Print(node, new Shape(table, row, column))),
            new XAttribute(Office + "value-type", "float"),
            new XAttribute(Office + "value", value.ToString("R", CultureInfo.InvariantCulture)),
        ];
    }

    public string? Read(string? attribute) =>
        attribute is not null && parser.TryParse(attribute, out var node) && node is not null ? canonical.Print(node, null) : null;

    private string? CellLanguage(TableCell cell) =>
        cell.Content.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Content.Runs).Select(run => run.Language).FirstOrDefault(language => !string.IsNullOrEmpty(language));
}

internal sealed class OdtSectionWriter(OdtColumnsCodec columns, OdtIndexCodec indexes, ISectionNoteCollection collection, OdtMeasure measure) : OdtXml
{
    private readonly OdtNextColumnBreak _breaks = new();

    public XElement Write(SectionBlock section, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var properties = new XElement(Style + "section-properties", columns.Write(section.Columns));
        if (!section.Columns.Balanced) properties.Add(new XAttribute(Text + "dont-balance-text-columns", "true"));
        if (section.IndentLeft.Value > 0) properties.Add(new XAttribute(Fo + "margin-left", measure.Length(section.IndentLeft)));
        if (section.IndentRight.Value > 0) properties.Add(new XAttribute(Fo + "margin-right", measure.Length(section.IndentRight)));
        if (section.Background is { } background) properties.Add(new XAttribute(Fo + "background-color", measure.Hex(background)));
        if (section.Index is null && session.Document.Body.Blocks.Contains(section) && collection.CollectsEndnotes(session.Document, section))
            properties.Add(new XElement(Text + "notes-configuration", new XAttribute(Text + "note-class", "endnote")));
        if (section.Index is { } index) return indexes.Write(section, index, sink.Register("section", null, [properties], "Sect"), sink, session, blocks);
        var element = new XElement(Text + "section",
            new XAttribute(Text + "style-name", sink.Register("section", null, [properties], "Sect")),
            new XAttribute(Text + "name", section.Name),
            new XAttribute(Xml + "id", section.Id),
            section.Protected ? new XAttribute(Text + "protected", "true") : null,
            section.ProtectionKey is { } key ? new XAttribute(Text + "protection-key", Convert.ToBase64String(key)) : null,
            section.ProtectionKey is { Length: 32 } ? new XAttribute(Text + "protection-key-digest-algorithm", "http://www.w3.org/2000/09/xmldsig#sha256") : null,
            section.Condition is { } condition ? new XAttribute(Text + "condition", condition) : null,
            session.PageColumnSections.TryGetValue(section.Id, out var pageStyle) ? new XAttribute(Pt + "page-columns", pageStyle) : null,
            section.StartsInNextColumn ? new XAttribute(Pt + "starts-in-next-column", "true") : null,
            section.StartsInNextColumn && NeedsColumnBreak(section) ? new XAttribute(Pt + "next-column-break", "written") : null,
            section.Hidden ? new XAttribute(Text + "display", "none") : section.Condition is not null ? new XAttribute(Text + "display", "condition") : null);
        if (section.LinkedFile is { } linked)
            element.Add(new XElement(Text + "section-source", new XAttribute(Xlink + "href", new LinkedFiles().ToPackageHref(linked)), new XAttribute(Xlink + "type", "simple")));
        blocks.Write(element, section.StartsInNextColumn && NeedsColumnBreak(section) ? WithColumnBreak(section.Content.Blocks) : section.Content.Blocks, sink, session);
        if (section.StartsInNextColumn && section.Content.Blocks.FirstOrDefault() is TableBlock or SectionBlock && _breaks.Place(element, sink))
            element.Add(new XAttribute(Pt + "next-column-break", "written"));
        return element;
    }

    private bool NeedsColumnBreak(SectionBlock section) =>
        section.Content.Blocks.FirstOrDefault() is ParagraphBlock { Content: { ColumnBreakBefore: not true, PageBreakBefore: not true } };

    private IReadOnlyList<Block> WithColumnBreak(IReadOnlyList<Block> blocks)
    {
        var first = (ParagraphBlock)blocks[0];
        var broken = new ParagraphBlock(first.Id, first.Content with { ColumnBreakBefore = true }) { Marks = first.Marks };
        return [broken, .. blocks.Skip(1)];
    }
}

internal sealed class OdtCellNumbers(PulseOffice.Documents.Editing.Tables.ICellValueText values, ITextCultures cultures) : OdtXml
{
    private const double OldestDate = -657435.0;
    private const double NewestDate = 2958466.0;

    private readonly XNamespace Number = OdfPackage.Namespaces.Number;

    public string Register(OdtStyleSink sink, CellNumberFormat format, Dictionary<CellNumberFormat, string> known, TextDocument document)
    {
        if (known.TryGetValue(format, out var name)) return name;
        name = "PtN" + (known.Count + 1).ToString(CultureInfo.InvariantCulture);
        known[format] = name;
        sink.Add(DataStyle(format, name, cultures.For(document.Language)));
        return name;
    }

    public IEnumerable<XAttribute> Values(TableCell cell, CellNumberFormat format, TextDocument document)
    {
        var paragraph = cell.Content.Blocks.OfType<ParagraphBlock>().FirstOrDefault();
        var text = paragraph?.Text ?? string.Empty;
        var culture = cultures.For(paragraph?.Content.Runs.Select(run => run.Language).FirstOrDefault(language => !string.IsNullOrEmpty(language)), document.Language);
        if (!values.TryValue(text, format, culture, out var value) && !values.TryValue(text, format, CultureInfo.InvariantCulture, out value)) return [];
        return format.Kind switch
        {
            CellValueKind.Percent => [new XAttribute(Office + "value-type", "percentage"), new XAttribute(Office + "value", Invariant(value))],
            CellValueKind.Currency => [new XAttribute(Office + "value-type", "currency"), new XAttribute(Office + "value", Invariant(value))],
            CellValueKind.Date when !Calendar(value) => [],
            CellValueKind.Date => [new XAttribute(Office + "value-type", "date"), new XAttribute(Office + "date-value", DateTime.FromOADate(value).ToString("yyyy-MM-dd'T'HH:mm:ss", CultureInfo.InvariantCulture))],
            _ => [new XAttribute(Office + "value-type", "float"), new XAttribute(Office + "value", Invariant(value))],
        };
    }

    public CellNumberFormat? Read(XElement? style)
    {
        if (style is null) return null;
        var number = style.Element(Number + "number");
        var decimals = int.TryParse((string?)number?.Attribute(Number + "decimal-places"), NumberStyles.Integer, CultureInfo.InvariantCulture, out var places) ? places : 2;
        var grouping = (string?)number?.Attribute(Number + "grouping") == "true";
        return style.Name.LocalName switch
        {
            "percentage-style" => new CellNumberFormat(CellValueKind.Percent, decimals, grouping),
            "currency-style" => new CellNumberFormat(CellValueKind.Currency, decimals, grouping) { Symbol = (string?)style.Element(Number + "currency-symbol") },
            "date-style" => new CellNumberFormat(CellValueKind.Date, 0, false) { LongDate = (string?)style.Element(Number + "month")?.Attribute(Number + "textual") == "true" },
            "number-style" => new CellNumberFormat(CellValueKind.Number, decimals, grouping),
            _ => null,
        };
    }

    private XElement DataStyle(CellNumberFormat format, string name, CultureInfo culture)
    {
        var number = new XElement(Number + "number",
            new XAttribute(Number + "decimal-places", format.Decimals),
            new XAttribute(Number + "min-decimal-places", format.Decimals),
            new XAttribute(Number + "min-integer-digits", 1),
            format.Grouping ? new XAttribute(Number + "grouping", "true") : null);
        return format.Kind switch
        {
            CellValueKind.Percent => new XElement(Number + "percentage-style", new XAttribute(Style + "name", name), number, new XElement(Number + "text", "%")),
            CellValueKind.Currency => new XElement(Number + "currency-style", new XAttribute(Style + "name", name), number,
                new XElement(Number + "text", " "), new XElement(Number + "currency-symbol", format.Symbol ?? culture.NumberFormat.CurrencySymbol)),
            CellValueKind.Date => new XElement(Number + "date-style", new XAttribute(Style + "name", name),
                new XElement(Number + "day", new XAttribute(Number + "style", "long")), new XElement(Number + "text", format.LongDate ? " " : "/"),
                new XElement(Number + "month", new XAttribute(Number + "style", "long"), format.LongDate ? new XAttribute(Number + "textual", "true") : null),
                new XElement(Number + "text", format.LongDate ? " " : "/"), new XElement(Number + "year", new XAttribute(Number + "style", "long"))),
            _ => new XElement(Number + "number-style", new XAttribute(Style + "name", name), number),
        };
    }

    private bool Calendar(double value) => double.IsFinite(value) && value >= OldestDate && value < NewestDate;

    private string Invariant(double value) => value.ToString("R", CultureInfo.InvariantCulture);
}
