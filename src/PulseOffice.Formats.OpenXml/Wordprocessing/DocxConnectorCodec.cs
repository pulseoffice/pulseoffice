using DocumentFormat.OpenXml;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Shapes;
using A = DocumentFormat.OpenXml.Drawing;
using W = DocumentFormat.OpenXml.Wordprocessing;
using WPS = DocumentFormat.OpenXml.Office2010.Word.DrawingShape;

namespace PulseOffice.Formats.OpenXml.Wordprocessing;

internal sealed class DocxConnectorCodec(XlsxShapeStyleMapper styles, OoxmlVectorPaths paths, OoxmlConnectionSites sites) : DocxGraphicCodec
{
    private const string FramePrefix = "docx-frame:";
    private readonly OoxmlAutomaticGlue _automatic = new();
    private readonly OoxmlConnectorSides _sides = new();

    public override string Uri => "http://schemas.microsoft.com/office/word/2010/wordprocessingShape";

    public override bool Writes(AnchoredContent content) => content is EmbeddedContent { Value: ConnectorObject };

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        var connector = (ConnectorObject)((EmbeddedContent)item.Content).Value;
        var visual = new WPS.NonVisualConnectorProperties();
        var start = Target(connector.Start, item, context);
        var end = Target(connector.End, item, context);
        var (leaving, arriving) = _sides.Of(connector, item.Size.Width.Value, item.Size.Height.Value);
        if (start is { } from) visual.Append(new A.StartConnection { Id = from, Index = Index(connector.Start, leaving, context) });
        if (end is { } to) visual.Append(new A.EndConnection { Id = to, Index = Index(connector.End, arriving, context) });
        _automatic.Write(visual, connector, start is not null, end is not null);

        OpenXmlElement geometry = connector.Path.Figures.Count > 0
            ? paths.Geometry(connector.Path)
            : new A.PresetGeometry(new A.AdjustValueList()) { Preset = new A.ShapeTypeValues(styles.Connector(connector.Shape)) };
        var properties = new WPS.ShapeProperties(Transform(item), geometry);
        properties.Append(new A.NoFill());
        properties.Append(styles.Line(connector.Style.Line));
        var shape = new WPS.WordprocessingShape();
        shape.Append(visual);
        shape.Append(properties);
        shape.Append(new WPS.TextBodyProperties());
        return shape;
    }

    public override bool Reads(OpenXmlElement root) => root is WPS.WordprocessingShape shape && shape.GetFirstChild<WPS.NonVisualConnectorProperties>() is not null;

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id)
    {
        var visual = root.GetFirstChild<WPS.NonVisualConnectorProperties>()!;
        var properties = root.GetFirstChild<WPS.ShapeProperties>();
        var custom = properties?.GetFirstChild<A.CustomGeometry>();
        var path = custom is null ? ShapeOutline.Empty : paths.Outline(custom);
        var style = properties is null ? ShapeStyle.Default : styles.Read(properties, null);
        var start = visual.GetFirstChild<A.StartConnection>();
        var end = visual.GetFirstChild<A.EndConnection>();
        var connector = _automatic.Read(new ConnectorObject
        {
            Id = id,
            Shape = custom is null ? styles.Connector(properties?.GetFirstChild<A.PresetGeometry>()?.Preset?.InnerText) : Kind(path),
            Path = path,
            Start = Endpoint(start?.Id?.Value, start?.Index?.Value),
            End = Endpoint(end?.Id?.Value, end?.Index?.Value),
            Style = ShapeStyle.Default with { Fill = ShapeFill.None, Line = style.Line },
        }, visual);
        var automatic = _automatic.Ends(visual);
        context.Connectors[id] = new GluedSites(automatic.Start ? null : start?.Index?.Value, automatic.End ? null : end?.Index?.Value);
        var transform = properties?.Transform2D;
        return new DocxGraphic(new EmbeddedContent(connector), NameOf(root), null, Rotation(transform))
        {
            FlipHorizontal = transform?.HorizontalFlip?.Value ?? false,
            FlipVertical = transform?.VerticalFlip?.Value ?? false,
        };
    }

    public ConnectorEndpoint Resolve(ConnectorEndpoint endpoint, uint? index, IReadOnlyDictionary<uint, string> frames, TextDocument document)
    {
        var resolved = Resolve(endpoint, frames);
        return index is { } site && resolved.ObjectId is { } id && document.Objects.Find(id) is { } target
            ? resolved with { Site = sites.Site(Shape(target), target.Size.Width.Value, target.Size.Height.Value, site) }
            : resolved;
    }

    private EmbeddedObject? Shape(AnchoredObject target) => (target.Content as EmbeddedContent)?.Value;

    private uint Index(ConnectorEndpoint endpoint, ConnectorSite side, DocxWriteContext context)
    {
        var target = context.Document.Objects.Find(endpoint.ObjectId!)!;
        return sites.Index(Shape(target), target.Size.Width.Value, target.Size.Height.Value, side);
    }

    private ConnectorEndpoint Resolve(ConnectorEndpoint endpoint, IReadOnlyDictionary<uint, string> frames) =>
        endpoint.ObjectId is { } raw && raw.StartsWith(FramePrefix, StringComparison.Ordinal)
            ? uint.TryParse(raw[FramePrefix.Length..], System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var frame) && frames.TryGetValue(frame, out var target)
                ? endpoint with { ObjectId = target }
                : ConnectorEndpoint.Free
            : endpoint;

    private uint? Target(ConnectorEndpoint endpoint, AnchoredObject item, DocxWriteContext context) =>
        endpoint.ObjectId is { Length: > 0 } target && target != item.Id && context.Document.Objects.Find(target) is { Anchor: not AsCharacterAnchor }
            ? (uint)context.Drawings[target]
            : null;

    private ConnectorEndpoint Endpoint(uint? frame, uint? index) =>
        frame is { } value ? new ConnectorEndpoint(FramePrefix + value.ToString(System.Globalization.CultureInfo.InvariantCulture), sites.Site(index)) : ConnectorEndpoint.Free;

    private ConnectorKind Kind(ShapeOutline path)
    {
        var segments = path.Figures.SelectMany(figure => figure.Segments).ToList();
        if (segments.Any(segment => segment is CubicSegment or ArcSegment)) return ConnectorKind.Curved;
        return segments.Count(segment => segment is LineSegment) > 1 ? ConnectorKind.Elbow : ConnectorKind.Straight;
    }
}
