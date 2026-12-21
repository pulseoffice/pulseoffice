using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Exchange.Description;

public interface IContentDescriber
{
    IDictionary<string, object?> Object(EmbeddedObject content);

    IDictionary<string, object?> Paragraph(TextParagraph paragraph);

    IDictionary<string, object?> Run(TextRun run);

    IDictionary<string, object?> Rich(RichText text);

    double Centimeters(Twip value);
}

public sealed class ContentDescriber(IShapeRichText shapeText) : IContentDescriber
{
    private const int MaximumTableCells = 2000;

    public ContentDescriber() : this(new ShapeRichText()) { }

    public double Centimeters(Twip value) => Math.Round(value.ToCentimeters(), 3);

    public IDictionary<string, object?> Object(EmbeddedObject content)
    {
        ArgumentNullException.ThrowIfNull(content);
        var description = new Dictionary<string, object?>
        {
            ["kind"] = content.Kind.ToString(),
            ["type"] = Family(content),
            ["id"] = content.Id,
            ["name"] = content.Name,
            ["title"] = content.Title,
            ["description"] = content.Description,
            ["naturalWidthCm"] = Centimeters(content.NaturalSize.Width),
            ["naturalHeightCm"] = Centimeters(content.NaturalSize.Height),
        };
        switch (content)
        {
            case ChartDefinition chart:
                Chart(chart, description);
                break;
            case RasterImageObject image:
                description["mediaType"] = image.MediaType;
                description["pixelWidth"] = image.PixelWidth;
                description["pixelHeight"] = image.PixelHeight;
                description["crop"] = new Dictionary<string, object?> { ["left"] = image.Crop.Left, ["top"] = image.Crop.Top, ["right"] = image.Crop.Right, ["bottom"] = image.Crop.Bottom };
                description["filter"] = image.Filter.ToString();
                description["brightness"] = image.Tone.Brightness;
                description["contrast"] = image.Tone.Contrast;
                description["transparency"] = image.Tone.Transparency;
                description["colorMode"] = image.Tone.Mode.ToString();
                description["linkPath"] = image.LinkPath;
                break;
            case ShapeObject shape:
                description["shape"] = shape.Shape.ToString();
                description["text"] = shape.Text ?? string.Empty;
                description["rotationDegrees"] = shape.RotationDegrees;
                description["flipHorizontal"] = shape.FlipHorizontal;
                description["flipVertical"] = shape.FlipVertical;
                description["styleName"] = shape.StyleName;
                if (!string.IsNullOrEmpty(shape.Text)) description["paragraphs"] = shapeText.ToRich(shape).Paragraphs.Select(Paragraph).ToList();
                break;
            case ShapeGroupObject group:
                description["rotationDegrees"] = group.RotationDegrees;
                description["children"] = group.Children.Select(child => Object(child.Content)).ToList();
                break;
            case DataTableObject table:
                Table(table, description);
                break;
            case PulseOffice.Document.Slicers.DataFilterObject filter:
                Filter(filter, description);
                break;
            case PulseOffice.Document.Forms.FormControlObject control:
                Control(control, description);
                break;
        }
        return description;
    }

    public IDictionary<string, object?> Paragraph(TextParagraph paragraph)
    {
        ArgumentNullException.ThrowIfNull(paragraph);
        return new Dictionary<string, object?>
        {
            ["text"] = paragraph.Text,
            ["style"] = paragraph.StyleName,
            ["align"] = paragraph.Align.ToString(),
            ["fontSize"] = paragraph.FontSize,
            ["bold"] = paragraph.Bold,
            ["italic"] = paragraph.Italic,
            ["bullet"] = paragraph.Bullet,
            ["numbered"] = paragraph.Numbered,
            ["listLevel"] = paragraph.BulletLevel + 1,
            ["listStyle"] = paragraph.ListStyleName,
            ["outlineLevel"] = paragraph.OutlineLevel,
            ["spaceBeforePt"] = paragraph.SpaceBefore,
            ["spaceAfterPt"] = paragraph.SpaceAfter,
            ["marginStartPt"] = paragraph.MarginLeft,
            ["marginEndPt"] = paragraph.MarginRight,
            ["indentPt"] = paragraph.Indent,
            ["lineSpacing"] = paragraph.LineHeight is { Mode: LineHeightMode.Proportional } proportional ? proportional.Value : paragraph.LineSpacing,
            ["lineHeight"] = paragraph.LineHeight is { } height ? new Dictionary<string, object?> { ["mode"] = height.Mode.ToString(), ["value"] = height.Value } : null,
            ["direction"] = paragraph.Direction?.ToString(),
            ["pageBreakBefore"] = paragraph.PageBreakBefore,
            ["columnBreakBefore"] = paragraph.ColumnBreakBefore,
            ["pageStyle"] = paragraph.PageStyleName,
            ["keepWithNext"] = paragraph.KeepWithNext,
            ["runs"] = paragraph.Runs.Select(Run).ToList(),
        };
    }

    public IDictionary<string, object?> Run(TextRun run)
    {
        ArgumentNullException.ThrowIfNull(run);
        return new Dictionary<string, object?>
        {
            ["text"] = run.Text,
            ["style"] = run.StyleName,
            ["font"] = run.Font,
            ["fontSize"] = run.FontSize,
            ["bold"] = run.Bold,
            ["italic"] = run.Italic,
            ["underline"] = run.Underline,
            ["strikethrough"] = run.Strikethrough,
            ["baseline"] = run.Baseline.ToString(),
            ["color"] = run.Color is { } color ? $"#{color & 0xFFFFFF:X6}" : null,
            ["highlight"] = run.Highlight is { } highlight ? $"#{highlight & 0xFFFFFF:X6}" : null,
            ["hyperlink"] = run.Hyperlink,
            ["field"] = run.Field == TextFieldKind.None ? null : run.Field.ToString(),
            ["fieldArgument"] = run.FieldArgument,
            ["language"] = run.Language,
            ["hidden"] = run.Hidden,
        };
    }

    public IDictionary<string, object?> Rich(RichText text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new Dictionary<string, object?>
        {
            ["role"] = text.Role.ToString(),
            ["text"] = text.PlainText,
            ["paragraphs"] = text.Paragraphs.Select(Paragraph).ToList(),
        };
    }

    private string Family(EmbeddedObject content) => content switch
    {
        ChartDefinition => "chart",
        RasterImageObject or VectorGraphicObject => "image",
        ShapeGroupObject => "group",
        DataTableObject => "table",
        PulseOffice.Drawing.IDrawingObject => "shape",
        _ => content.Kind.ToString().ToLowerInvariant(),
    };

    private void Chart(ChartDefinition chart, Dictionary<string, object?> description)
    {
        var series = chart.InlineData?.Series;
        description["chartType"] = chart.Type.ToString();
        description["chartTitle"] = chart.ChartTitle;
        description["seriesCount"] = chart.HasSeriesSources ? chart.SeriesSources!.Count : series?.Count ?? chart.SeriesNames?.Count ?? 0;
        description["seriesNames"] = series is { } items ? items.Select((item, index) => chart.ExplicitSeriesName(index) ?? item.Name).ToList() : chart.SeriesNames;
        description["categories"] = chart.InlineData?.Categories;
        description["sourceSheet"] = chart.SourceSheet;
        description["sourceRange"] = chart.SourceRange;
        description["legend"] = chart.Legend.ToString();
        description["categoryAxisTitle"] = chart.CategoryAxisTitle;
        description["valueAxisTitle"] = chart.ValueAxisTitle;
    }

    private void Filter(PulseOffice.Document.Slicers.DataFilterObject filter, Dictionary<string, object?> description)
    {
        description["filterKind"] = filter is PulseOffice.Document.Slicers.TimelineObject ? "timeline" : "slicer";
        description["field"] = filter.Target.FieldName;
        description["table"] = filter.Target.TableName;
        description["caption"] = filter.Caption;
        description["filtering"] = filter.IsFiltering;
        description["shown"] = PulseOffice.Document.Slicers.SlicerFallbackText.Lines(filter).Skip(1).ToList();
    }

    private void Control(PulseOffice.Document.Forms.FormControlObject control, Dictionary<string, object?> description)
    {
        var properties = control.Properties;
        description["controlKind"] = control.ControlKind.ToString();
        description["controlName"] = properties.Name;
        description["label"] = properties.Label;
        description["linkedCell"] = properties.LinkedCell;
        description["sourceRange"] = properties.SourceRange;
        description["items"] = properties.Items;
        description["group"] = properties.Group;
        description["enabled"] = properties.Enabled;
        description["readOnly"] = properties.ReadOnly;
        description["tooltip"] = properties.Tooltip;
        description["valueText"] = properties.Value.Text;
        description["valueNumber"] = properties.Value.Number;
        description["checked"] = properties.Value.Checked.ToString();
        description["selected"] = properties.Value.SelectedIndices.Select(index => index + 1).ToList();
        description["minimum"] = properties.Range?.Minimum;
        description["maximum"] = properties.Range?.Maximum;
    }

    private void Table(DataTableObject table, Dictionary<string, object?> description)
    {
        var header = table.Style.HeaderRow ? 1 : 0;
        var columns = table.Snapshot.Columns.Count;
        var rows = table.Snapshot.Rows.Count;
        foreach (var text in table.CellTexts)
        {
            rows = Math.Max(rows, text.Row + 1);
            columns = Math.Max(columns, text.Column + 1);
        }
        rows += header;
        description["rows"] = rows;
        description["columns"] = columns;
        description["merges"] = table.Merges.Select(merge => new Dictionary<string, object?>
        {
            ["row"] = merge.Row + 1 + header, ["column"] = merge.Column + 1, ["rowSpan"] = merge.RowSpan, ["columnSpan"] = merge.ColumnSpan,
        }).ToList();
        var cells = new List<List<string>>();
        for (var row = 0; row < rows && (row * columns) < MaximumTableCells; row++)
        {
            var line = new List<string>();
            for (var column = 0; column < columns; column++) line.Add(CellText(table, row - header, column));
            cells.Add(line);
        }
        description["cells"] = cells;
    }

    private string CellText(DataTableObject table, int row, int column)
    {
        if (table.CellTexts.FirstOrDefault(text => text.Row == row && text.Column == column) is { } rich) return rich.PlainText;
        if (row == TableCellFormat.HeaderRow)
            return column < table.Snapshot.Columns.Count ? table.Snapshot.Columns[column].Name : string.Empty;
        return row >= 0 && row < table.Snapshot.Rows.Count && column < table.Snapshot.Rows[row].Count
            ? Convert.ToString(table.Snapshot.Rows[row][column], System.Globalization.CultureInfo.InvariantCulture) ?? string.Empty
            : string.Empty;
    }
}
