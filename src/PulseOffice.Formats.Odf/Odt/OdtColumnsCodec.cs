using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Documents.Blocks;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed class OdtColumnsCodec(OdtMeasure measure) : OdtXml
{
    public XElement Write(SectionColumns columns) => Write(columns, null);

    public XElement Write(SectionColumns columns, Twip? width)
    {
        var element = new XElement(Style + "columns", new XAttribute(Fo + "column-count", Math.Max(1, columns.Count)));
        if (columns.Uneven)
        {
            var texts = Texts(columns, width);
            element.Add(columns.Spans.Select((span, index) =>
            {
                var start = StartIndent(columns, index);
                var end = EndIndent(columns, index);
                return new XElement(Style + "column",
                    new XAttribute(Style + "rel-width", Math.Max(1L, texts[index] + start.Value + end.Value).ToString(CultureInfo.InvariantCulture) + "*"),
                    new XAttribute(Fo + "start-indent", measure.Length(start)),
                    new XAttribute(Fo + "end-indent", measure.Length(end)));
            }));
        }
        else element.Add(new XAttribute(Fo + "column-gap", measure.Length(columns.Gap)));
        if (columns.Separator) element.Add(Separator(columns.SeparatorLine));
        if (columns.BalancedBeforeSection) element.Add(new XAttribute(Pt + "balanced-before-section", "true"));
        return element;
    }

    private static long[] Texts(SectionColumns columns, Twip? width)
    {
        var weights = columns.Spans.Select(span => (long)Math.Max(0, span.Width.Value)).ToArray();
        if (width is not { Value: > 0 } total) return weights;
        var room = Math.Max(columns.Count, total.Value - columns.Spans.Take(columns.Count - 1).Sum(span => (long)span.Gap.Value));
        var sum = Math.Max(1L, weights.Sum());
        return [.. weights.Select(weight => room * weight / sum)];
    }

    private static Twip StartIndent(SectionColumns columns, int index) =>
        index == 0 ? Twip.Zero : new Twip(columns.Spans[index - 1].Gap.Value / 2);

    private static Twip EndIndent(SectionColumns columns, int index) =>
        index == columns.Spans.Count - 1 ? Twip.Zero : new Twip(columns.Spans[index].Gap.Value - columns.Spans[index].Gap.Value / 2);

    public SectionColumns Read(XElement? properties) => Read(properties, null);

    public SectionColumns Read(XElement? properties, Twip? width)
    {
        var element = properties?.Element(Style + "columns");
        if (element is null) return SectionColumns.Single;
        var count = Math.Clamp(measure.Integer((string?)element.Attribute(Fo + "column-count")) ?? 1, 1, SectionColumns.LargestCount);
        var gap = measure.Twips((string?)element.Attribute(Fo + "column-gap"));
        if (gap is null && element.Elements(Style + "column").Skip(1).FirstOrDefault() is { } second)
            gap = (measure.Twips((string?)second.Attribute(Fo + "start-indent")) ?? Twip.Zero) * 2;
        var balanced = (string?)properties!.Attribute(Text + "dont-balance-text-columns") != "true";
        if (count <= 1 && balanced && element.Element(Style + "column-sep") is null) return SectionColumns.Single;
        var columns = new SectionColumns(Math.Max(1, count), gap ?? Twip.Zero)
        {
            Separator = element.Element(Style + "column-sep") is { } sep && (string?)sep.Attribute(Style + "style") != "none",
            SeparatorLine = Separator(element.Element(Style + "column-sep")),
            Balanced = balanced,
            BalancedBeforeSection = (string?)element.Attribute(Pt + "balanced-before-section") == "true",
        };
        return Spans(element, columns, width) is { } spans ? columns with { Spans = spans } : columns;
    }

    private XElement Separator(ColumnSeparatorLine line)
    {
        var element = new XElement(Style + "column-sep",
            new XAttribute(Style + "style", line.Style switch
            {
                BorderLineStyle.Dotted => "dotted",
                BorderLineStyle.Dashed => "dashed",
                _ => "solid",
            }),
            new XAttribute(Style + "width", measure.Points(line.Width)),
            new XAttribute(Style + "color", measure.Hex(line.Color)),
            new XAttribute(Style + "height", Math.Clamp(line.HeightPercent, 0, ColumnSeparatorLine.FullHeight).ToString(CultureInfo.InvariantCulture) + "%"),
            new XAttribute(Style + "vertical-align", line.Alignment switch
            {
                ColumnSeparatorAlignment.Middle => "middle",
                ColumnSeparatorAlignment.Bottom => "bottom",
                _ => "top",
            }));
        if (line.Style == BorderLineStyle.Double) element.Add(new XAttribute(Pt + "line-style", "double"));
        return element;
    }

    private ColumnSeparatorLine Separator(XElement? element)
    {
        if (element is null) return ColumnSeparatorLine.Default;
        var style = (string?)element.Attribute(Pt + "line-style") == "double" ? BorderLineStyle.Double : (string?)element.Attribute(Style + "style") switch
        {
            "dotted" => BorderLineStyle.Dotted,
            "dashed" or "dot-dashed" => BorderLineStyle.Dashed,
            _ => BorderLineStyle.Solid,
        };
        var width = measure.Points((string?)element.Attribute(Style + "width")) is { } points && double.IsFinite(points) && points > 0 ? Math.Min(points, 72) : ColumnSeparatorLine.Default.Width;
        var height = (string?)element.Attribute(Style + "height") is { Length: > 1 } text && text.EndsWith('%')
            && double.TryParse(text[..^1], NumberStyles.Float, CultureInfo.InvariantCulture, out var percent) && double.IsFinite(percent)
            ? (int)Math.Round(Math.Clamp(percent, 0, ColumnSeparatorLine.FullHeight))
            : ColumnSeparatorLine.FullHeight;
        return new ColumnSeparatorLine(style, width, measure.Color((string?)element.Attribute(Style + "color")) ?? ColumnSeparatorLine.Default.Color)
        {
            HeightPercent = height,
            Alignment = (string?)element.Attribute(Style + "vertical-align") switch
            {
                "middle" => ColumnSeparatorAlignment.Middle,
                "bottom" => ColumnSeparatorAlignment.Bottom,
                _ => ColumnSeparatorAlignment.Top,
            },
        };
    }

    private List<ColumnSpan>? Spans(XElement element, SectionColumns columns, Twip? width)
    {
        var items = element.Elements(Style + "column").ToList();
        if (columns.Count <= 1 || items.Count != columns.Count) return null;
        var weights = items.Select(item => RelativeWidth((string?)item.Attribute(Style + "rel-width"))).ToList();
        if (weights.Any(weight => weight <= 0)) return null;
        var starts = items.Select(item => measure.Twips((string?)item.Attribute(Fo + "start-indent")) ?? Twip.Zero).ToList();
        var ends = items.Select(item => measure.Twips((string?)item.Attribute(Fo + "end-indent")) ?? Twip.Zero).ToList();
        var texts = element.Attribute(Fo + "column-gap") is not null
            ? weights
            : TextWidths(weights, starts, ends, width);
        var spans = items.Select((_, index) => new ColumnSpan(
            new Twip(texts[index]),
            index == items.Count - 1 ? Twip.Zero : ends[index] + starts[index + 1])).ToList();
        var uneven = texts.Distinct().Skip(1).Any() || spans.Take(spans.Count - 1).Select(span => span.Gap).Distinct().Skip(1).Any();
        return uneven ? spans : null;
    }

    private static List<int> TextWidths(List<int> weights, List<Twip> starts, List<Twip> ends, Twip? width)
    {
        var scale = width is { Value: > 0 } total ? total.Value / (double)weights.Sum(weight => (long)weight) : 1.0;
        return [.. weights.Select((weight, index) => Math.Max(1, (int)Math.Round(weight * scale) - starts[index].Value - ends[index].Value))];
    }

    private int RelativeWidth(string? text) =>
        text is { Length: > 1 } && text.EndsWith('*') && int.TryParse(text[..^1], NumberStyles.Integer, CultureInfo.InvariantCulture, out var weight) ? Math.Min(weight, 1_000_000) : 0;
}
