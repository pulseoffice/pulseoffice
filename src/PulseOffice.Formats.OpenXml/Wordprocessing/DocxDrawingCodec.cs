using System.Globalization;
using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Charts;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Drawing.Freeform;
using PulseOffice.Drawing.Fontwork;
using PulseOffice.Formats;
using PulseOffice.Foundation.Units;
using A = DocumentFormat.OpenXml.Drawing;
using C = DocumentFormat.OpenXml.Drawing.Charts;
using DW = DocumentFormat.OpenXml.Drawing.Wordprocessing;
using PIC = DocumentFormat.OpenXml.Drawing.Pictures;
using W = DocumentFormat.OpenXml.Wordprocessing;
using WPS = DocumentFormat.OpenXml.Office2010.Word.DrawingShape;
using WPG = DocumentFormat.OpenXml.Office2010.Word.DrawingGroup;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

public delegate IEnumerable<OpenXmlElement> DocxBlockSink(BlockContainer blocks);

public delegate List<Block> DocxBlockSource(IEnumerable<OpenXmlElement> elements);

public sealed class DocxDrawingCodec(IEnumerable<DocxGraphicCodec> codecs, IEnumerable<DocxInlineObjectCodec> inline, DocxValues values)
{
    private readonly IReadOnlyList<DocxInlineObjectCodec> _inline = [.. inline];

    private const string AnchorExtension = "urn:pulseoffice:docx:anchor";
    private const long WrapPolygonSpan = 21600;
    private static readonly XNamespace Pulse = "urn:pulseoffice:docx";

    private readonly IReadOnlyList<DocxGraphicCodec> _codecs = [.. codecs];

    private readonly DocxObjectAlignments _alignments = new();
    private readonly OoxmlRangeLinkMapper _rangeLinks = new();
    private readonly DrawingML.DrawingAspectLock _aspect = new();

    private DW.NonVisualGraphicFrameDrawingProperties FrameProperties(AnchoredObject item) =>
        _aspect.FrameLocks((item.Content as EmbeddedContent)?.Value) is { } locks
            ? new DW.NonVisualGraphicFrameDrawingProperties(locks)
            : new DW.NonVisualGraphicFrameDrawingProperties();

    private readonly IReadOnlyList<(HorizontalRelation Relation, DW.HorizontalRelativePositionValues Word)> _horizontal =
    [
        (HorizontalRelation.Column, DW.HorizontalRelativePositionValues.Column),
        (HorizontalRelation.Paragraph, DW.HorizontalRelativePositionValues.Column),
        (HorizontalRelation.PageArea, DW.HorizontalRelativePositionValues.Margin),
        (HorizontalRelation.Page, DW.HorizontalRelativePositionValues.Page),
        (HorizontalRelation.Margin, DW.HorizontalRelativePositionValues.LeftMargin),
        (HorizontalRelation.Character, DW.HorizontalRelativePositionValues.Character),
        (HorizontalRelation.EndMargin, DW.HorizontalRelativePositionValues.RightMargin),
        (HorizontalRelation.InsideMargin, DW.HorizontalRelativePositionValues.InsideMargin),
        (HorizontalRelation.OutsideMargin, DW.HorizontalRelativePositionValues.OutsideMargin),
    ];

    private readonly IReadOnlyList<(VerticalRelation Relation, DW.VerticalRelativePositionValues Word)> _vertical =
    [
        (VerticalRelation.Paragraph, DW.VerticalRelativePositionValues.Paragraph),
        (VerticalRelation.ParagraphArea, DW.VerticalRelativePositionValues.Paragraph),
        (VerticalRelation.PageArea, DW.VerticalRelativePositionValues.Margin),
        (VerticalRelation.Page, DW.VerticalRelativePositionValues.Page),
        (VerticalRelation.Margin, DW.VerticalRelativePositionValues.TopMargin),
        (VerticalRelation.Line, DW.VerticalRelativePositionValues.Line),
        (VerticalRelation.Character, DW.VerticalRelativePositionValues.Line),
        (VerticalRelation.BottomMargin, DW.VerticalRelativePositionValues.BottomMargin),
        (VerticalRelation.InsideMargin, DW.VerticalRelativePositionValues.InsideMargin),
        (VerticalRelation.OutsideMargin, DW.VerticalRelativePositionValues.OutsideMargin),
    ];

    public void Glue(TextDocument document, DocxReadContext context)
    {
        if (_codecs.OfType<DocxConnectorCodec>().FirstOrDefault() is not { } connectors) return;
        foreach (var (id, glued) in context.Connectors)
        {
            if (document.Objects.Find(id) is not { Content: EmbeddedContent { Value: ConnectorObject connector } content } item) continue;
            var settled = connector with { Start = connectors.Resolve(connector.Start, glued.Start, context.Frames, document), End = connectors.Resolve(connector.End, glued.End, context.Frames, document) };
            document.Objects.Exchange(item.CopyAs(item.Id, item.Anchor, new EmbeddedContent(settled, content.Story, content.MemberStories)));
        }
    }

        public bool Writes(AnchoredObject item) =>
        _inline.Any(codec => codec.Writes(item.Content))
        || _codecs.Any(codec => codec.Writes(item.Content) && (codec is not DocxGroupCodec group || group.Complete(item.Content)));

    public bool Inline(AnchoredObject item) => _inline.Any(codec => codec.Writes(item.Content) && !codec.Positions);

    public OpenXmlElement? Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        if (_inline.FirstOrDefault(codec => codec.Writes(item.Content)) is { } inline) return inline.Write(item, context);
        if (_codecs.FirstOrDefault(codec => codec.Writes(item.Content)) is not { } codec) return null;
        var graphic = new A.Graphic(new A.GraphicData(codec.Write(item, context, blocks)) { Uri = codec.Uri });
        var id = (uint)context.Drawings[item.Id];
        var properties = new DW.DocProperties { Id = id, Name = item.Name ?? "Object " + values.Text((int)id) };
        if (item.Content is EmbeddedContent { Value.Description: { } description }) properties.Description = description;
        if (item.Content is EmbeddedContent { Value.Title: { } title }) properties.Title = title;
        if (item.Hyperlink is { Length: > 0 } link)
        {
            var click = new A.HyperlinkOnClick { Id = context.Link(link) };
            if (item.HyperlinkTip is { Length: > 0 } tip) click.Tooltip = tip;
            properties.Append(click);
        }
        if (item.Anchor is PageAnchor or ParagraphAnchor || item.WrapFirstParagraph && item.Anchor is not AsCharacterAnchor) properties.Append(Marker(item.Anchor, item.WrapFirstParagraph));
        if (item.Content is EmbeddedContent { Value: RasterImageObject or VectorGraphicObject } linked && linked.Value.RangeLink is { } range) _rangeLinks.Mark(properties, range);
        var extent = new DW.Extent { Cx = item.Size.Width.Value * PulseOffice.Foundation.Units.Emu.PerTwip, Cy = item.Size.Height.Value * PulseOffice.Foundation.Units.Emu.PerTwip };
        var spacing = item.WrapSpacing;
        if (item.Anchor is AsCharacterAnchor)
            return new W.Run(new W.Drawing(new DW.Inline(extent, new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 }, properties,
                FrameProperties(item), graphic)
            {
                DistanceFromTop = (uint)Emu(spacing.Top), DistanceFromBottom = (uint)Emu(spacing.Bottom),
                DistanceFromLeft = (uint)Emu(spacing.Left), DistanceFromRight = (uint)Emu(spacing.Right),
            }));

        var horizontal = _horizontal.First(pair => pair.Relation == item.Placement.Horizontal).Word;
        var vertical = _vertical.First(pair => pair.Relation == item.Placement.Vertical).Word;
        var anchor = new DW.Anchor(
            new DW.SimplePosition { X = 0, Y = 0 },
            new DW.HorizontalPosition(_alignments.Horizontal(item.Placement.HorizontalAlign) is { } across ? new DW.HorizontalAlignment(across) : (OpenXmlElement)new DW.PositionOffset(values.Text((int)Emu(item.Placement.X)))) { RelativeFrom = horizontal },
            new DW.VerticalPosition(_alignments.Vertical(item.Placement.VerticalAlign) is { } down ? new DW.VerticalAlignment(down) : (OpenXmlElement)new DW.PositionOffset(values.Text((int)Emu(item.Placement.Y)))) { RelativeFrom = vertical },
            extent,
            new DW.EffectExtent { LeftEdge = 0, TopEdge = 0, RightEdge = 0, BottomEdge = 0 },
            Wrap(item),
            properties,
            FrameProperties(item),
            graphic)
        {
            DistanceFromTop = (uint)Emu(spacing.Top), DistanceFromBottom = (uint)Emu(spacing.Bottom),
            DistanceFromLeft = (uint)Emu(spacing.Left), DistanceFromRight = (uint)Emu(spacing.Right),
            SimplePos = false,
            RelativeHeight = (uint)Math.Max(0, item.ZOrder + 1) * 1024,
            BehindDoc = item.InBackground,
            Locked = false,
            LayoutInCell = item.LayoutInCell,
            AllowOverlap = item.AllowOverlap,
        };
        return new W.Run(new W.Drawing(anchor));
    }

    private string? Named(DW.DocProperties? properties) =>
        properties?.Name?.Value is { Length: > 0 } name && name != "Object " + values.Text((int)(properties.Id?.Value ?? 0)) ? name : null;

    public AnchoredObject? Read(W.Drawing drawing, DocxReadContext context, DocxBlockSource blocks, string paragraphId)
    {
        var inline = drawing.Inline;
        var anchor = drawing.Anchor;
        var data = (OpenXmlElement?)inline ?? anchor;
        if (data?.Descendants<A.GraphicData>().FirstOrDefault() is not { } graphicData) return null;
        var id = context.Document.NextId("obj");
        var root = graphicData.ChildElements.FirstOrDefault(child => _codecs.Any(codec => codec.Reads(child)));
        var graphic = root is null ? null : _codecs.Where(codec => codec.Reads(root)).Select(codec => codec.Read(root, context, blocks, id)).FirstOrDefault(found => found is not null);
        if (graphic is null)
        {
            context.Losses.Add("DOCX102");
            return null;
        }

        var extent = inline?.Extent ?? anchor?.Extent;
        var size = new DocumentSize(Length(extent?.Cx?.Value ?? 0), Length(extent?.Cy?.Value ?? 0));
        var properties = inline?.DocProperties ?? anchor?.GetFirstChild<DW.DocProperties>();
        if (properties?.Id?.Value is { } frame) context.Frames.TryAdd(frame, id);
        ObjectAnchor objectAnchor = inline is not null ? new AsCharacterAnchor(paragraphId) : Marker(properties, paragraphId) ?? new CharacterAnchor(paragraphId);
        var placed = Placed(graphic, id, objectAnchor, size, inline, anchor, 0, 0, context);
        if (anchor is not null) placed.WrapFirstParagraph = WrapsFirstParagraph(properties);
        return placed;
    }

    private AnchoredObject Placed(DocxGraphic graphic, string id, ObjectAnchor objectAnchor, DocumentSize size, DW.Inline? inline, DW.Anchor? anchor, double shiftX, double shiftY, DocxReadContext context)
    {
        var properties = inline?.DocProperties ?? anchor?.GetFirstChild<DW.DocProperties>();
        var content = graphic.Content;
        if (content is EmbeddedContent embedded)
            content = embedded.With(embedded.Value with { Description = properties?.Description?.Value, Title = properties?.Title?.Value is { Length: > 0 } title ? title : embedded.Value.Title, NaturalSize = size, RangeLink = properties is null ? null : _rangeLinks.Read(properties) });
        var source = (OpenXmlElement?)inline ?? anchor!;
        if (content is EmbeddedContent framed && _aspect.FrameLocked(source)) content = framed.With(framed.Value.WithAspectLock(true));
        var turned = graphic.FlipHorizontal && Math.Abs(graphic.Rotation - 180) < 0.01;
        var item = new AnchoredObject(id, objectAnchor, content, size)
        {
            Name = Named(properties) ?? graphic.Name,
            RotationDegrees = turned ? 0 : graphic.Rotation,
            FlipHorizontal = !turned && graphic.FlipHorizontal,
            FlipVertical = turned ? !graphic.FlipVertical : graphic.FlipVertical,
            WrapSpacing = new Margins(Length(Distance(source, "distL")), Length(Distance(source, "distT")), Length(Distance(source, "distR")), Length(Distance(source, "distB"))),
            Hyperlink = properties?.GetFirstChild<A.HyperlinkOnClick>()?.Id?.Value is { Length: > 0 } relationship ? context.Link(relationship) : null,
            HyperlinkTip = properties?.GetFirstChild<A.HyperlinkOnClick>()?.Tooltip?.Value is { Length: > 0 } tooltip ? tooltip : null,
        };
        if (anchor is not null)
        {
            var horizontal = anchor.HorizontalPosition;
            var vertical = anchor.VerticalPosition;
            item.Placement = new ObjectPlacement(
                Twip((values.Integer(horizontal?.PositionOffset?.Text) ?? 0) + shiftX),
                Twip((values.Integer(vertical?.PositionOffset?.Text) ?? 0) + shiftY))
            {
                Horizontal = _horizontal.FirstOrDefault(pair => pair.Word == horizontal?.RelativeFrom?.Value, (HorizontalRelation.Paragraph, default)).Relation,
                Vertical = _vertical.FirstOrDefault(pair => pair.Word == vertical?.RelativeFrom?.Value, (VerticalRelation.Paragraph, default)).Relation,
                HorizontalAlign = _alignments.Horizontal(horizontal?.HorizontalAlignment?.Text),
                VerticalAlign = _alignments.Vertical(vertical?.VerticalAlignment?.Text),
            };
            item.InBackground = anchor.BehindDoc?.Value ?? false;
            item.LayoutInCell = anchor.LayoutInCell?.Value ?? true;
            item.AllowOverlap = anchor.AllowOverlap?.Value ?? true;
            item.ZOrder = (int)Math.Min(anchor.RelativeHeight?.Value ?? 0, int.MaxValue);
            item.Wrap = Wrap(anchor);
            var polygon = anchor.GetFirstChild<DW.WrapTight>()?.WrapPolygon ?? anchor.GetFirstChild<DW.WrapThrough>()?.WrapPolygon;
            item.WrapContour = anchor.GetFirstChild<DW.WrapTight>() is not null || anchor.GetFirstChild<DW.WrapThrough>() is not null;
            item.WrapInsideContour = anchor.GetFirstChild<DW.WrapThrough>() is not null;
            item.Contour = Contour(polygon);
        }

        return item;
    }

    private long Emu(Twip value) => value.Value * PulseOffice.Foundation.Units.Emu.PerTwip;

    private const int LargestLength = 633_600;

    private Twip Twip(double emu) => new((int)Math.Clamp(Math.Round(emu / PulseOffice.Foundation.Units.Emu.PerTwip), -LargestLength, LargestLength));

    private Twip Length(double emu) => new((int)Math.Clamp(Math.Round(emu / PulseOffice.Foundation.Units.Emu.PerTwip), 0, LargestLength));

    private long Distance(OpenXmlElement element, string name) =>
        long.TryParse(element.GetAttributes().FirstOrDefault(attribute => attribute.LocalName == name).Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) ? value : 0;

    private OpenXmlElement Wrap(AnchoredObject item)
    {
        if (!item.WrapContour || item.Wrap is WrapMode.Through or WrapMode.None or WrapMode.TopAndBottom) return Square(item);
        var text = item.Wrap switch
        {
            WrapMode.Left => DW.WrapTextValues.Left,
            WrapMode.Right => DW.WrapTextValues.Right,
            WrapMode.Optimal => DW.WrapTextValues.Largest,
            _ => DW.WrapTextValues.BothSides,
        };
        var points = item.Contour?.Points is { Count: >= 3 } outline ? outline : [new(0, 0), new(0, 1), new(1, 1), new(1, 0)];
        var polygon = new DW.WrapPolygon(new DW.StartPoint { X = Unit(points[0].X), Y = Unit(points[0].Y) }) { Edited = item.Contour is { Edited: true } };
        foreach (var point in points.Skip(1).Append(points[0])) polygon.Append(new DW.LineTo { X = Unit(point.X), Y = Unit(point.Y) });
        return item.WrapInsideContour ? new DW.WrapThrough(polygon) { WrapText = text } : new DW.WrapTight(polygon) { WrapText = text };
    }

    private long Unit(double fraction) => (long)Math.Round(Math.Clamp(fraction, 0, 1) * WrapPolygonSpan);

    private ObjectContour? Contour(DW.WrapPolygon? polygon)
    {
        if (polygon is null) return null;
        var points = polygon.ChildElements.Select(child => child switch
        {
            DW.StartPoint start => new ContourPoint((start.X?.Value ?? 0) / (double)WrapPolygonSpan, (start.Y?.Value ?? 0) / (double)WrapPolygonSpan),
            DW.LineTo line => new ContourPoint((line.X?.Value ?? 0) / (double)WrapPolygonSpan, (line.Y?.Value ?? 0) / (double)WrapPolygonSpan),
            _ => (ContourPoint?)null,
        }).OfType<ContourPoint>().Select(point => new ContourPoint(Math.Round(point.X, 4), Math.Round(point.Y, 4))).ToList();
        if (points.Count > 1 && points[^1] == points[0]) points.RemoveAt(points.Count - 1);
        var edited = polygon.Edited?.Value == true;
        return points.Count >= 3 && (edited || !Rectangular(points)) ? new ObjectContour(points) { Edited = edited } : null;
    }

    private bool Rectangular(IReadOnlyList<ContourPoint> points) =>
        points.All(point => Near(point.X, 0) && Near(point.Y, 0) || Near(point.X, 1) && Near(point.Y, 0) || Near(point.X, 0) && Near(point.Y, 1) || Near(point.X, 1) && Near(point.Y, 1));

    private bool Near(double value, double edge) => Math.Abs(value - edge) <= EdgeTolerance;

    private const double EdgeTolerance = 0.02;

    private OpenXmlElement Square(AnchoredObject item) => item.Wrap switch
    {
        WrapMode.Parallel => new DW.WrapSquare { WrapText = DW.WrapTextValues.BothSides },
        WrapMode.Left => new DW.WrapSquare { WrapText = DW.WrapTextValues.Left },
        WrapMode.Right => new DW.WrapSquare { WrapText = DW.WrapTextValues.Right },
        WrapMode.Optimal => new DW.WrapSquare { WrapText = DW.WrapTextValues.Largest },
        WrapMode.Through => new DW.WrapNone(),
        _ => new DW.WrapTopBottom(),
    };

    private WrapMode Wrap(DW.Anchor anchor)
    {
        if (anchor.GetFirstChild<DW.WrapNone>() is not null) return WrapMode.Through;
        if (anchor.GetFirstChild<DW.WrapTopBottom>() is not null) return WrapMode.TopAndBottom;
        var text = anchor.GetFirstChild<DW.WrapSquare>()?.WrapText?.Value
                   ?? anchor.GetFirstChild<DW.WrapTight>()?.WrapText?.Value
                   ?? anchor.GetFirstChild<DW.WrapThrough>()?.WrapText?.Value;
        return text == DW.WrapTextValues.Left ? WrapMode.Left
            : text == DW.WrapTextValues.Right ? WrapMode.Right
            : text == DW.WrapTextValues.Largest ? WrapMode.Optimal
            : WrapMode.Parallel;
    }

    private A.NonVisualDrawingPropertiesExtensionList Marker(ObjectAnchor anchor, bool wrapFirst)
    {
        var element = new XElement(Pulse + "anchor",
            new XAttribute("type", anchor switch { PageAnchor => "page", ParagraphAnchor => "paragraph", _ => "character" }),
            anchor is PageAnchor page ? new XAttribute("page", page.PageNumber) : null,
            wrapFirst ? new XAttribute("wrap-first-paragraph", "1") : null);
        var extension = new A.NonVisualDrawingPropertiesExtension { Uri = AnchorExtension };
        extension.InnerXml = element.ToString(SaveOptions.DisableFormatting);
        return new A.NonVisualDrawingPropertiesExtensionList(extension);
    }

    private ObjectAnchor? Marker(DW.DocProperties? properties, string paragraphId)
    {
        var extension = properties?.Descendants<A.NonVisualDrawingPropertiesExtension>().FirstOrDefault(item => item.Uri?.Value == AnchorExtension);
        if (extension is null) return null;
        XElement element;
        try { element = XElement.Parse(extension.InnerXml); }
        catch (System.Xml.XmlException) { return new ParagraphAnchor(paragraphId); }
        return (string?)element.Attribute("type") switch
        {
            "page" => new PageAnchor(int.TryParse((string?)element.Attribute("page"), System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out var page) && page > 0 ? page : 1),
            "character" => null,
            _ => new ParagraphAnchor(paragraphId),
        };
    }

    private bool WrapsFirstParagraph(DW.DocProperties? properties)
    {
        var extension = properties?.Descendants<A.NonVisualDrawingPropertiesExtension>().FirstOrDefault(item => item.Uri?.Value == AnchorExtension);
        if (extension is null) return false;
        try { return (string?)XElement.Parse(extension.InnerXml).Attribute("wrap-first-paragraph") == "1"; }
        catch (System.Xml.XmlException) { return false; }
    }
}
