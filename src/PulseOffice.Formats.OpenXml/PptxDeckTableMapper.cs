using DocumentFormat.OpenXml;
using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

public sealed class PptxDeckTableMapper
{
    private readonly PptxTableStyleResolver? _styles;

    public PptxDeckTableMapper()
    {
    }

    internal PptxDeckTableMapper(PptxTableStyleResolver styles) => _styles = styles;

    private readonly OptimalColumnSizing _optimal = new(new PulseOffice.Document.Tables.ColumnWidths());
    private const string GridStyleId = "{5940675A-B579-460E-94D1-54222C63F5DA}";
    private const string TableUri = "http://schemas.openxmlformats.org/drawingml/2006/table";

    private readonly PptxGridTableStyles _grid = new(new TableGridLook());

    private const string NumberUri = "{8C3A1E52-6F0D-4B7A-9C1E-2D5B7A0F4E91}";

    private const string NumberNamespace = "urn:pulseoffice:table";

    private readonly OoxmlRangeLinkMapper _rangeLinks = new();
    private const string RangeLinkUri = "{3F7B2C14-9D5E-4A61-B8C0-6E1D2A4F7B35}";

    private readonly TableNumberColumns _numberColumns = new();

    public P.GraphicFrame Build(ObjectElement element, DataTableObject table, uint id) => Build(element, table, id, null);

    internal P.GraphicFrame Build(ObjectElement element, DataTableObject table, uint id, string? gridStyleId)
    {
        var snapshot = table.Snapshot;
        var columns = snapshot.Columns.Count;
        var fractions = table.Layout.ColumnFractions.Count == columns && columns > 0
            ? table.Layout.ColumnFractions
            : _optimal.Apply(table).ColumnFractions;
        var frameWidth = element.Bounds.Width.Value * PulseOffice.Foundation.Units.Emu.PerTwip;

        var tbl = new D.Table(new D.TableProperties
        {
            FirstRow = table.Style.HeaderRow,
            BandRow = table.Style.BandedRows,
            BandColumn = table.Style.BandedColumns ? new DocumentFormat.OpenXml.BooleanValue(true) : null,
            FirstColumn = table.Style.FirstColumn ? new DocumentFormat.OpenXml.BooleanValue(true) : null,
            LastColumn = table.Style.LastColumn ? new DocumentFormat.OpenXml.BooleanValue(true) : null,
            LastRow = table.Style.LastRow ? new DocumentFormat.OpenXml.BooleanValue(true) : null,
        });

        if (!table.Style.OwnLook && table.Style.Grid)
            tbl.TableProperties!.Append(new D.TableStyleId(gridStyleId ?? GridStyleId));
        if (table.RangeLink is { } link) tbl.TableProperties!.Append(RangeLinkExtension(link));

        var grid = new D.TableGrid();
        for (var c = 0; c < columns; c++)
            grid.Append(new D.GridColumn { Width = (long)Math.Round(frameWidth * (c < fractions.Count ? fractions[c] : 1.0 / columns)) });
        tbl.Append(grid);

        var cells = new TableCellIndex(table);
        if (table.Style.HeaderRow && columns > 0)
            tbl.Append(BodyRow([.. snapshot.Columns.Select(col => (object?)col.Name)], TableCellFormat.HeaderRow, columns, table, cells, Height(table, 0)));

        var offset = table.Style.HeaderRow && columns > 0 ? 1 : 0;
        for (var r = 0; r < snapshot.Rows.Count; r++)
            tbl.Append(BodyRow(snapshot.Rows[r], r, columns, table, cells, Height(table, r + offset)));

        return new P.GraphicFrame(
            new P.NonVisualGraphicFrameProperties(
                new P.NonVisualDrawingProperties { Id = id, Name = "Table" },
                new P.NonVisualGraphicFrameDrawingProperties(),
                new P.ApplicationNonVisualDrawingProperties()),
            new P.Transform(
                new D.Offset { X = element.Bounds.Left.Value * PulseOffice.Foundation.Units.Emu.PerTwip, Y = element.Bounds.Top.Value * PulseOffice.Foundation.Units.Emu.PerTwip },
                new D.Extents { Cx = element.Bounds.Width.Value * PulseOffice.Foundation.Units.Emu.PerTwip, Cy = element.Bounds.Height.Value * PulseOffice.Foundation.Units.Emu.PerTwip }),
            new D.Graphic(new D.GraphicData(tbl) { Uri = TableUri }));
    }

    private long Height(DataTableObject table, int displayed) =>
        (long)Math.Round(TableMetrics.RowHeight(table, displayed) * ((double)PulseOffice.Foundation.Units.Emu.PerPoint));

    private D.TableRow BodyRow(
        IReadOnlyList<object?> cells, int rowIndex, int columns, DataTableObject table, TableCellIndex index, long height)
    {
        var row = new D.TableRow { Height = height };

        for (var c = 0; c < columns; c++)
        {
            var value = c < cells.Count ? cells[c] : null;
            var number = rowIndex < 0 ? null : index.Number(rowIndex, c, value);
            var text = number?.Shown ?? value?.ToString() ?? string.Empty;
            var format = index.Format(rowIndex, c);
            var cell = Cell(text, index.Text(rowIndex, c, text), format?.VerticalAlign ?? CellVerticalAlign.Top, table.Style.FontSize, table.Style.OwnLook ? format?.Look ?? TableCellLook.Plain : null);
            if (format is { HasLayout: true }) Laid(cell.TableCellProperties!, format);
            if (rowIndex >= 0) Valued(cell, value, number);

            if (index.Origin(rowIndex, c) is { } origin)
            {
                if (origin.ColumnSpan > 1) cell.GridSpan = origin.ColumnSpan;
                if (origin.RowSpan > 1) cell.RowSpan = origin.RowSpan;
            }
            else if (index.Cover(rowIndex, c) is { } cover)
            {
                if (c > cover.Column) cell.HorizontalMerge = true;
                if (rowIndex > cover.Row) cell.VerticalMerge = true;
            }

            row.Append(cell);
        }

        return row;
    }

    private D.TableCell Cell(string text, TableCellText? rich, CellVerticalAlign valign, double size, TableCellLook? look)
    {
        var properties = new D.TableCellProperties();
        if (valign == CellVerticalAlign.Center) properties.Anchor = D.TextAnchoringTypeValues.Center;
        else if (valign == CellVerticalAlign.Bottom) properties.Anchor = D.TextAnchoringTypeValues.Bottom;
        if (look is not null)
        {
            properties.Append(
                Border(new D.LeftBorderLineProperties(), look.Left),
                Border(new D.RightBorderLineProperties(), look.Right),
                Border(new D.TopBorderLineProperties(), look.Top),
                Border(new D.BottomBorderLineProperties(), look.Bottom));
            properties.Append(look.FillHex is { } fill ? new D.SolidFill(Rgb(fill)) : new D.NoFill());
        }

        var body = new D.TextBody(new D.BodyProperties(), new D.ListStyle());
        IReadOnlyList<TableCellParagraph> lines = rich?.Paragraphs
            ?? text.Replace("\r\n", "\n", StringComparison.Ordinal).Split('\n').Select(line => new TableCellParagraph([new TableTextRun(line)])).ToList();
        foreach (var line in lines)
        {
            var paragraph = new D.Paragraph();
            if ((line.Alignment ?? look?.Horizontal) is { } horizontal)
                paragraph.Append(new D.ParagraphProperties
                {
                    Alignment = horizontal switch
                    {
                        CellHorizontalAlign.Center => D.TextAlignmentTypeValues.Center,
                        CellHorizontalAlign.Right => D.TextAlignmentTypeValues.Right,
                        CellHorizontalAlign.Justify => D.TextAlignmentTypeValues.Justified,
                        _ => D.TextAlignmentTypeValues.Left,
                    },
                });
            if (line.Text.Length == 0) paragraph.Append(new D.EndParagraphRunProperties { FontSize = Hundredths(look?.FontSize ?? size) });
            foreach (var run in line.Runs.Where(run => run.Text.Length > 0))
            {
                var pieces = run.Text.Split('\n');
                for (var i = 0; i < pieces.Length; i++)
                {
                    if (i > 0) paragraph.Append(new D.Break(RunProperties(look, run, size)));
                    if (pieces[i].Length > 0) paragraph.Append(new D.Run(RunProperties(look, run, size), new D.Text(pieces[i])));
                }
            }
            body.Append(paragraph);
        }
        return new D.TableCell(body, properties);
    }

    private D.RunProperties RunProperties(TableCellLook? look, TableTextRun run, double size)
    {
        if (look is not null) return RunProperties(run.Over(look), size);
        var properties = new D.RunProperties { FontSize = Hundredths(run.FontSize ?? size) };
        if (run.Bold is { } bold) properties.Bold = bold;
        if (run.Italic is { } italic) properties.Italic = italic;
        if (run.Underline is { } underline) properties.Underline = underline ? D.TextUnderlineValues.Single : D.TextUnderlineValues.None;
        if (run.Strikethrough is { } strike) properties.Strike = strike ? D.TextStrikeValues.SingleStrike : D.TextStrikeValues.NoStrike;
        if (run.TextHex is { } ink) properties.Append(new D.SolidFill(Rgb(ink)));
        if (run.FontFamily is { Length: > 0 } family) properties.Append(new D.LatinFont { Typeface = family });
        return properties;
    }

    private void Laid(D.TableCellProperties properties, TableCellFormat format)
    {
        if (format.Margins is { } margins)
        {
            properties.LeftMargin = Emus(margins.Left);
            properties.RightMargin = Emus(margins.Right);
            properties.TopMargin = Emus(margins.Top);
            properties.BottomMargin = Emus(margins.Bottom);
        }
        properties.Vertical = format.Direction switch
        {
            CellTextDirection.Down => D.TextVerticalValues.Vertical,
            CellTextDirection.Up => D.TextVerticalValues.Vertical270,
            CellTextDirection.Stacked => D.TextVerticalValues.WordArtVertical,
            _ => null,
        };
    }

    private const double MostMarginPoints = 1584;

    private int Emus(double points) => (int)Math.Round(Math.Clamp(points, 0, MostMarginPoints) * PulseOffice.Foundation.Units.Emu.PerPoint);

    private double Points(double? emus, double fallback) =>
        emus is { } value && value >= 0 ? Math.Min(value / (double)PulseOffice.Foundation.Units.Emu.PerPoint, MostMarginPoints) : fallback;

    private int Hundredths(double points) => (int)Math.Round(points * 100);

    private D.RunProperties RunProperties(TableCellLook? look, double size)
    {
        var run = new D.RunProperties { FontSize = Hundredths(size) };
        if (look is null) return run;
        if (look.FontSize is { } own) run.FontSize = Hundredths(own);
        run.Bold = look.Bold;
        if (look.Italic) run.Italic = true;
        if (look.Underline) run.Underline = D.TextUnderlineValues.Single;
        if (look.Strikethrough) run.Strike = D.TextStrikeValues.SingleStrike;
        if (look.TextHex is { } ink) run.Append(new D.SolidFill(Rgb(ink)));
        if (look.FontFamily is { Length: > 0 } family) run.Append(new D.LatinFont { Typeface = family });
        return run;
    }

    private TBorder Border<TBorder>(TBorder border, TableBorderLine? line) where TBorder : OpenXmlCompositeElement
    {
        if (line is null)
        {
            border.Append(new D.NoFill());
            return border;
        }
        border.SetAttribute(new OpenXmlAttribute("w", string.Empty, ((long)Math.Round(line.WidthPoints * ((double)PulseOffice.Foundation.Units.Emu.PerPoint))).ToString(System.Globalization.CultureInfo.InvariantCulture)));
        border.Append(new D.SolidFill(Rgb(line.ColorHex)));
        return border;
    }

    private void Valued(D.TableCell cell, object? value, TableCellNumber? number)
    {
        if (value is not (double or float or decimal or int or long or short or byte)) return;
        var amount = Convert.ToDouble(value, System.Globalization.CultureInfo.InvariantCulture);
        if (!double.IsFinite(amount)) return;
        var element = new OpenXmlUnknownElement("pt", "number", NumberNamespace);
        element.SetAttribute(new OpenXmlAttribute("value", string.Empty, amount.ToString("R", System.Globalization.CultureInfo.InvariantCulture)));
        if (number?.FormatCode is { Length: > 0 } code) element.SetAttribute(new OpenXmlAttribute("format", string.Empty, code));
        var extension = new D.Extension { Uri = NumberUri };
        extension.AppendChild(element);
        cell.Append(new D.ExtensionList(extension));
    }

    private D.ExtensionList RangeLinkExtension(SheetRangeLink link)
    {
        var element = new OpenXmlUnknownElement("pt", "rangeLink", NumberNamespace);
        _rangeLinks.Fill(element, link);
        var extension = new D.Extension { Uri = RangeLinkUri };
        extension.AppendChild(element);
        return new D.ExtensionList(extension);
    }

    private SheetRangeLink? RangeLinkOf(D.Table tbl)
    {
        var element = tbl.TableProperties?.GetFirstChild<D.ExtensionList>()?.Elements<D.Extension>()
            .Where(extension => extension.Uri?.Value == RangeLinkUri)
            .SelectMany(extension => extension.ChildElements)
            .FirstOrDefault(child => child.LocalName == "rangeLink" && child.NamespaceUri == NumberNamespace);
        return element is null ? null : _rangeLinks.From(element);
    }

    private TableCellNumber? NumberOf(D.TableCell cell, int row, int column)
    {
        var element = cell.GetFirstChild<D.ExtensionList>()?.Elements<D.Extension>()
            .Where(extension => extension.Uri?.Value == NumberUri)
            .SelectMany(extension => extension.ChildElements)
            .FirstOrDefault(child => child.LocalName == "number" && child.NamespaceUri == NumberNamespace);
        if (element is null) return null;
        var attributes = element.GetAttributes();
        var raw = attributes.FirstOrDefault(attribute => attribute.LocalName == "value").Value;
        if (!double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value)) return null;
        var code = attributes.FirstOrDefault(attribute => attribute.LocalName == "format").Value;
        return new TableCellNumber(row, column, value, code is { Length: > 0 } ? code : null, CellText(cell));
    }

    private D.RgbColorModelHex Rgb(string hex) => new() { Val = hex.TrimStart('#').ToUpperInvariant() };

    public ObjectElement? Read(P.GraphicFrame frame, string id) => Read(frame, id, null);

    internal ObjectElement? Read(P.GraphicFrame frame, string id, DocumentFormat.OpenXml.Packaging.PresentationPart? presentation)
    {
        var tbl = frame.Graphic?.GraphicData?.GetFirstChild<D.Table>();
        if (tbl is null) return null;

        var rows = tbl.Elements<D.TableRow>().Take(ImportedTableLimits.SlideTableRows).ToList();
        if (rows.Count == 0) return null;

        var firstRow = tbl.TableProperties?.FirstRow?.Value ?? false;
        var bandRow = tbl.TableProperties?.BandRow?.Value ?? false;
        var gridCount = tbl.TableGrid?.Elements<D.GridColumn>().Take(ImportedTableLimits.SlideTableColumns).Count() ?? 0;
        var columnCount = Math.Max(1, Math.Max(gridCount, rows.Max(row => Cells(row).Count())));
        rows = rows.Take(Math.Max(1, ImportedTableLimits.SlideTableCells / columnCount)).ToList();
        var headerCells = Cells(rows[0]).Select(CellText).ToList();

        var columns = Enumerable.Range(0, columnCount)
            .Select(i => new DataColumn(firstRow && i < headerCells.Count ? headerCells[i] : string.Empty, DataValueKind.Text))
            .ToList();

        var dataRows = (firstRow ? rows.Skip(1) : rows)
            .Select(r =>
            {
                var values = Cells(r).Select(CellText).Cast<object?>().ToList();
                while (values.Count < columnCount) values.Add(string.Empty);
                return (IReadOnlyList<object?>)values;
            })
            .ToList();

        var baseSize = BaseFontSize(tbl);
        var merges = new List<TableMerge>();
        var cellFormats = new List<TableCellFormat>();
        var cellTexts = new List<TableCellText>();
        var numbers = new List<TableCellNumber>();
        var headerShift = firstRow ? 1 : 0;
        for (var displayed = 0; displayed < rows.Count; displayed++)
        {
            var r = displayed - headerShift;
            var cellElements = Cells(rows[displayed]).ToList();
            for (var c = 0; c < cellElements.Count; c++)
            {
                if (cellElements[c].HorizontalMerge?.Value == true || cellElements[c].VerticalMerge?.Value == true) continue;
                if (RichText(cellElements[c], r, c, baseSize) is { } rich) cellTexts.Add(rich);
                if (r >= 0 && NumberOf(cellElements[c], r, c) is { } number) numbers.Add(number);
                var colSpan = Math.Clamp(cellElements[c].GridSpan?.Value ?? 1, 1, cellElements.Count - c);
                var rowSpan = Math.Clamp(cellElements[c].RowSpan?.Value ?? 1, 1, rows.Count - displayed);
                if (colSpan > 1 || rowSpan > 1) merges.Add(new TableMerge(r, c, rowSpan, colSpan));

                if (Format(cellElements[c], r, c) is { } format) cellFormats.Add(format);
            }
        }

        var named = _styles?.Style(tbl, presentation);
        var namedGrid = _grid.IsOurs(named)
            || tbl.TableProperties?.GetFirstChild<D.TableStyleId>()?.Text is { } styleId && string.Equals(styleId, GridStyleId, StringComparison.OrdinalIgnoreCase);
        var cellLooks = tbl.Descendants<D.TableCellProperties>().Any(cell => cell.HasChildren);
        var ownLook = _styles is not null && !(namedGrid && !cellLooks) && _styles.HasLook(tbl, presentation);
        var accent = !ownLook && _grid.IsOurs(named) ? _grid.AccentOf(named!) : null;
        if (ownLook)
        {
            var style = _styles!.Style(tbl, presentation);
            var properties = tbl.TableProperties;
            var flags = new TableFlags(firstRow, properties?.LastRow?.Value ?? false, properties?.FirstColumn?.Value ?? false,
                properties?.LastColumn?.Value ?? false, bandRow, properties?.BandColumn?.Value ?? false);
            cellFormats.Clear();
            for (var displayed = 0; displayed < rows.Count; displayed++)
            {
                var row = displayed - (firstRow ? 1 : 0);
                var cells = Cells(rows[displayed]).ToList();
                for (var c = 0; c < cells.Count && c < columnCount; c++)
                {
                    var look = _styles.Look(style, flags, cells[c], displayed, c, rows.Count, columnCount, presentation?.SlideMasterParts.FirstOrDefault()?.ThemePart);
                    cellFormats.Add((Format(cells[c], row, c) ?? new TableCellFormat(row, c, CellVerticalAlign.Top)) with { Look = look });
                }
            }
            cellTexts = [.. cellTexts.Select(text => BeyondLook(text, cellFormats)).OfType<TableCellText>()];
        }

        var bounds = ReadBounds(frame.Transform);
        var content = new DataTableObject
        {
            Id = id,
            Query = new DataQuerySource { ConnectionId = string.Empty, Sql = string.Empty },
            Snapshot = new DataSnapshot { Columns = columns, Rows = dataRows },
            Style = new DataTableStyle
            {
                HeaderRow = firstRow,
                BandedRows = bandRow,
                FontSize = baseSize,
                BandedColumns = tbl.TableProperties?.BandColumn?.Value ?? false,
                FirstColumn = tbl.TableProperties?.FirstColumn?.Value ?? false,
                LastColumn = tbl.TableProperties?.LastColumn?.Value ?? false,
                LastRow = tbl.TableProperties?.LastRow?.Value ?? false,
                OwnLook = ownLook,
                Grid = !ownLook,
                AccentHex = accent,
            },
            Merges = merges,
            CellFormats = cellFormats,
            CellTexts = cellTexts,
            Layout = ReadLayout(tbl, rows),
        };

        return new ObjectElement { Id = id, Bounds = bounds, Content = _numberColumns.Settled(content, numbers) with { RangeLink = RangeLinkOf(tbl) } };
    }

    private IEnumerable<D.TableCell> Cells(D.TableRow row) => row.Elements<D.TableCell>().Take(ImportedTableLimits.SlideTableColumns);

    private const double DefaultSideMarginPoints = 7.2;

    private const double DefaultEdgeMarginPoints = 3.6;

    private TableCellFormat? Format(D.TableCell cell, int row, int column)
    {
        var properties = cell.TableCellProperties;
        var anchor = properties?.Anchor?.Value;
        var align = anchor == D.TextAnchoringTypeValues.Center ? CellVerticalAlign.Center
            : anchor == D.TextAnchoringTypeValues.Bottom ? CellVerticalAlign.Bottom
            : CellVerticalAlign.Top;
        var margins = properties is not null && (properties.LeftMargin is not null || properties.RightMargin is not null || properties.TopMargin is not null || properties.BottomMargin is not null)
            ? new TableCellMargins(Points(properties.LeftMargin?.Value, DefaultSideMarginPoints), Points(properties.RightMargin?.Value, DefaultSideMarginPoints),
                Points(properties.TopMargin?.Value, DefaultEdgeMarginPoints), Points(properties.BottomMargin?.Value, DefaultEdgeMarginPoints))
            : null;
        var vertical = properties?.Vertical?.Value;
        var direction = vertical == D.TextVerticalValues.Vertical || vertical == D.TextVerticalValues.EastAsianVetical || vertical == D.TextVerticalValues.MongolianVertical ? CellTextDirection.Down
            : vertical == D.TextVerticalValues.Vertical270 ? CellTextDirection.Up
            : vertical == D.TextVerticalValues.WordArtVertical || vertical == D.TextVerticalValues.WordArtLeftToRight ? CellTextDirection.Stacked
            : CellTextDirection.Horizontal;
        var format = new TableCellFormat(row, column, align) { Margins = margins, Direction = direction };
        return align == CellVerticalAlign.Top && !format.HasLayout ? null : format;
    }

    private TableLayout ReadLayout(D.Table tbl, IReadOnlyList<D.TableRow> rows)
    {
        var widths = tbl.TableGrid?.Elements<D.GridColumn>().Take(ImportedTableLimits.SlideTableColumns).Select(g => (double)(g.Width?.Value ?? 0)).ToList() ?? [];
        var heights = rows.Select(r => (r.Height?.Value ?? 0) / ((double)PulseOffice.Foundation.Units.Emu.PerPoint)).ToList();
        var total = widths.Sum();
        return new TableLayout
        {
            ColumnFractions = widths.Count > 0 && widths.All(w => w > 0) ? [.. widths.Select(w => w / total)] : [],
            RowHeights = heights.Count > 0 && heights.All(h => h > 0) ? [.. heights.Select(h => Math.Round(h, 2))] : [],
        };
    }

    private string CellText(D.TableCell cell) =>
        string.Join("\n", cell.TextBody?.Elements<D.Paragraph>().Select(paragraph => string.Concat(paragraph.ChildElements.Select(child => child switch
        {
            D.Run run => run.Text?.Text ?? string.Empty,
            D.Field field => field.Text?.Text ?? string.Empty,
            D.Break => "\n",
            _ => string.Empty,
        }))) ?? []);

    private TableCellText? RichText(D.TableCell cell, int row, int column, double baseSize)
    {
        var paragraphs = cell.TextBody?.Elements<D.Paragraph>().Select(paragraph => new TableCellParagraph([.. Merged(paragraph.ChildElements.Select(child => child switch
        {
            D.Run run => RunOf(run.Text?.Text ?? string.Empty, run.RunProperties, baseSize),
            D.Field field => RunOf(field.Text?.Text ?? string.Empty, field.RunProperties, baseSize),
            D.Break line => RunOf("\n", line.RunProperties, baseSize),
            _ => null,
        }).OfType<TableTextRun>())])
        {
            Alignment = AlignmentOf(paragraph.ParagraphProperties?.Alignment?.Value),
        }).ToList() ?? [];
        var text = new TableCellText(row, column, paragraphs);
        return text.IsPlain ? null : text;
    }

    private CellHorizontalAlign? AlignmentOf(D.TextAlignmentTypeValues? value) =>
        value == D.TextAlignmentTypeValues.Center ? CellHorizontalAlign.Center
        : value == D.TextAlignmentTypeValues.Right ? CellHorizontalAlign.Right
        : value == D.TextAlignmentTypeValues.Justified ? CellHorizontalAlign.Justify
        : null;

    private TableCellText? BeyondLook(TableCellText text, IReadOnlyList<TableCellFormat> formats)
    {
        if (formats.FirstOrDefault(format => format.Row == text.Row && format.Column == text.Column)?.Look is not { } look) return text;
        var stripped = (text with
        {
            Paragraphs = [.. text.Paragraphs.Select(paragraph => paragraph with { Runs = [.. Merged(paragraph.Runs.Select(run => run.Beyond(look)))] })],
        }).AlignedBeyond(look);
        return stripped.IsPlain ? null : stripped;
    }

    private IEnumerable<TableTextRun> Merged(IEnumerable<TableTextRun> runs)
    {
        TableTextRun? pending = null;
        foreach (var run in runs)
        {
            if (pending is not null && pending.SameFormat(run)) pending = pending with { Text = pending.Text + run.Text };
            else
            {
                if (pending is not null) yield return pending;
                pending = run;
            }
        }
        if (pending is not null) yield return pending;
    }

    private const double LargestFontSize = 4000;

    private const double PresentationTableFontSize = 18;

    private double SizeOf(OpenXmlElement? properties) =>
        (properties as D.TextCharacterPropertiesType)?.FontSize?.Value is { } size && size > 0 && size / 100.0 <= LargestFontSize ? size / 100.0 : PresentationTableFontSize;

    private double BaseFontSize(D.Table tbl) =>
        tbl.Descendants<D.Run>().Select(run => SizeOf(run.RunProperties))
            .GroupBy(size => size).OrderByDescending(group => group.Count()).ThenBy(group => group.Key).Select(group => group.Key)
            .DefaultIfEmpty(tbl.Descendants<D.EndParagraphRunProperties>().Select(SizeOf).FirstOrDefault(PresentationTableFontSize)).First();

    private TableTextRun RunOf(string text, OpenXmlElement? properties, double baseSize)
    {
        if (properties is not D.TextCharacterPropertiesType format) return new TableTextRun(text) { FontSize = PresentationTableFontSize != baseSize ? PresentationTableFontSize : null };
        var underline = format.Underline?.Value;
        var strike = format.Strike?.Value;
        return new TableTextRun(text)
        {
            Bold = format.Bold?.Value,
            Italic = format.Italic?.Value,
            Underline = underline is null ? null : underline != D.TextUnderlineValues.None,
            Strikethrough = strike is null ? null : strike != D.TextStrikeValues.NoStrike,
            FontSize = SizeOf(format) is var size && size != baseSize ? size : null,
            TextHex = format.GetFirstChild<D.SolidFill>()?.RgbColorModelHex?.Val?.Value is { Length: 6 } hex ? "#" + hex.ToUpperInvariant() : null,
            FontFamily = format.GetFirstChild<D.LatinFont>()?.Typeface?.Value is { Length: > 0 and <= 256 } family && !family.StartsWith('+') ? family : null,
        };
    }

    private DocumentRect ReadBounds(P.Transform? xfrm)
    {
        var offset = xfrm?.Offset;
        var extents = xfrm?.Extents;
        return new DocumentRect(
            new Twip((int)((offset?.X?.Value ?? 0) / PulseOffice.Foundation.Units.Emu.PerTwip)),
            new Twip((int)((offset?.Y?.Value ?? 0) / PulseOffice.Foundation.Units.Emu.PerTwip)),
            new Twip((int)((extents?.Cx?.Value ?? 0) / PulseOffice.Foundation.Units.Emu.PerTwip)),
            new Twip((int)((extents?.Cy?.Value ?? 0) / PulseOffice.Foundation.Units.Emu.PerTwip)));
    }
}
