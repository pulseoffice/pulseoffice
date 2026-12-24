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

public sealed class OdfImageTypes
{
    private readonly IReadOnlyList<(string Extension, string MediaType)> _types =
        [("png", "image/png"), ("jpg", "image/jpeg"), ("jpeg", "image/jpeg"), ("gif", "image/gif"), ("bmp", "image/bmp"), ("tif", "image/tiff"), ("tiff", "image/tiff"), ("webp", "image/webp"), ("wmf", "image/x-wmf"), ("emf", "image/x-emf")];

    public string Extension(string mediaType) =>
        _types.Where(type => type.MediaType == mediaType).Select(type => type.Extension).DefaultIfEmpty("png").First();

    public string MediaTypeOf(string href)
    {
        var extension = href[(href.LastIndexOf('.') + 1)..].ToLowerInvariant();
        return _types.Where(type => type.Extension == extension).Select(type => type.MediaType).DefaultIfEmpty("image/png").First();
    }
}

internal abstract class DeckObjectCodec
{

    protected static readonly XNamespace Draw = OdfPackage.Namespaces.Draw;
    protected static readonly XNamespace Svg = OdfPackage.Namespaces.Svg;
    protected static readonly XNamespace Xlink = OdfPackage.Namespaces.Xlink;
    protected static readonly XNamespace Text = OdfPackage.Namespaces.Text;
    protected static readonly XNamespace Xml = OdfPackage.Namespaces.Xml;
    protected static readonly XNamespace Table = OdfPackage.Namespaces.Table;
    protected static readonly XNamespace Style = OdfPackage.Namespaces.Style;

    protected OdfHrefs Hrefs { get; } = new();

    protected XElement Placed(XName name, ObjectElement element, params object?[] content) =>
        Styled(name, element, null, content);

    protected XElement Styled(XName name, ObjectElement element, string? styleName, params object?[] content) =>
        new(name,
            styleName is null ? null : new XAttribute(Draw + "style-name", styleName),
            new XAttribute(Xml + "id", element.Id),
            new XAttribute(Draw + "id", element.Id),
            new XAttribute(Svg + "x", Cm(element.Bounds.Left)),
            new XAttribute(Svg + "y", Cm(element.Bounds.Top)),
            new XAttribute(Svg + "width", Cm(element.Bounds.Width)),
            new XAttribute(Svg + "height", Cm(element.Bounds.Height)),
            content);

    protected XElement Embedded(XName name, string href, params object[] content) =>
        new(name, content,
            new XAttribute(Xlink + "href", href),
            new XAttribute(Xlink + "type", "simple"),
            new XAttribute(Xlink + "show", "embed"),
            new XAttribute(Xlink + "actuate", "onLoad"));

    protected DocumentRect Bounds(XElement node) => new(
        ReadCm(node.Attribute(Svg + "x")), ReadCm(node.Attribute(Svg + "y")),
        ReadCm(node.Attribute(Svg + "width")), ReadCm(node.Attribute(Svg + "height")));

    protected double Centimeters(string value) => (new OdfLength().Parse(value) ?? Twip.Zero).ToCentimeters();

    protected string Cm(Twip value) => (value.Value / PulseOffice.Foundation.Units.Twip.PerCentimeter).ToString("0.###", CultureInfo.InvariantCulture) + "cm";

    private Twip ReadCm(XAttribute? attribute) => new OdfLength().Parse(attribute?.Value, Twip.Zero);
}

internal sealed class DeckPathCodec(IShapePathWriter paths, OdfShapeStyleReader styles) : DeckObjectCodec
{
    private const int Box = 21600;

    public XElement Build(ObjectElement element, ShapeOutline outline, string styleName)
    {
        return Styled(Draw + "path", element, styleName,
            new XAttribute(Svg + "viewBox", $"0 0 {Box} {Box}"),
            new XAttribute(Svg + "d", paths.Write(outline.Scaled(Box, Box))));
    }

    private ShapeOutline? Outline(XElement node)
    {
        var outline = (string?)node.Attribute(Svg + "d") is { } data
            ? new SvgPathParser().Parse(data)
            : (string?)node.Attribute(Draw + "points") is { } points ? Polyline(points, node.Name == Draw + "polygon") : null;
        return outline is null || outline.Figures.Count == 0 ? null : new OdfViewBox(node, Box).Normalize(outline);
    }

    private ShapeOutline Polyline(string text, bool closed)
    {
        var points = text.Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Select(pair => pair.Split(','))
            .Where(parts => parts.Length == 2)
            .Select(parts => (Ok: double.TryParse(parts[0], NumberStyles.Float, CultureInfo.InvariantCulture, out var x) & double.TryParse(parts[1], NumberStyles.Float, CultureInfo.InvariantCulture, out var y) && double.IsFinite(x) && double.IsFinite(y), Point: new ShapePoint(x, y)))
            .Where(item => item.Ok)
            .Select(item => item.Point)
            .ToList();
        if (points.Count < 2) return ShapeOutline.Empty;
        List<ShapeSegment> segments = [new MoveSegment(points[0]), .. points.Skip(1).Select(point => new LineSegment(point))];
        if (closed) segments.Add(new CloseSegment());
        return new ShapeOutline([new ShapeFigure(segments)]);
    }

    public ObjectElement? Read(XElement node, string id, IReadOnlyDictionary<string, XElement>? definitions = null)
    {
        if (Outline(node) is not { } outline) return null;

        var styleName = (string?)node.Attribute(Draw + "style-name");
        var style = definitions is null ? ShapeStyle.Default : styles.Read(styleName is not null && definitions.TryGetValue(styleName, out var found) ? found : null, definitions);
        var path = FreeformPath.FromOutline(outline) with { Filled = style.Fill.Kind != ShapeFillKind.None && node.Name != Draw + "polyline" && node.Name != Draw + "line" };
        return new ObjectElement
        {
            Id = id,
            Bounds = Bounds(node),
            Content = new FreeformObject
            {
                Id = id,
                Path = path,
                Style = style,
                StyleName = styleName is not null && definitions is not null && definitions.TryGetValue(styleName, out var automatic)
                    ? (string?)automatic.Attribute(Style + "parent-style-name")
                    : null,
            },
        };
    }
}

internal sealed class OdfViewBox
{
    private readonly double _left;
    private readonly double _top;
    private readonly double _width;
    private readonly double _height;

    public OdfViewBox(XElement node, double fallback)
    {
        var parts = ((string?)node.Attribute(OdfPackage.Namespaces.Svg + "viewBox"))?.Split([' ', ','], StringSplitOptions.RemoveEmptyEntries);
        var values = parts?.Select(part => double.TryParse(part, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) ? value : double.NaN).ToArray();
        var valid = values is { Length: 4 } && values.All(double.IsFinite) && values[2] > 0 && values[3] > 0;
        (_left, _top, _width, _height) = valid ? (values![0], values[1], values[2], values[3]) : (0, 0, fallback, fallback);
    }

    public ShapeOutline Normalize(ShapeOutline outline) =>
        new SegmentMapper(point => new ShapePoint((point.X - _left) / _width, (point.Y - _top) / _height), 1 / _width, 1 / _height).Map(outline);
}

internal sealed class DeckShapeCodec(IShapePresets presets, OdfShapeStyleReader styles, IOdfParagraphText paragraphs, IArcFlattener? flattener = null, IShapeGeometry? geometry = null) : DeckObjectCodec
{
    private readonly EnhancedPathWriter _path = new();
    private readonly IShapeGeometry _geometry = geometry ?? new ShapeGeometry();
    private readonly IArcFlattener _flattener = flattener ?? new ArcFlattener();
    private readonly OdfArcGeometry _arcs = new();
    private readonly OdfLiteralEnhancedPath _literal = new(presets);
    private readonly OdfComputedGeometry _computed = new();
    private readonly System.Runtime.CompilerServices.ConditionalWeakTable<IReadOnlyDictionary<string, XElement>, OdfShapeListSource> _lists = new();

    private OdfShapeListSource ListsOf(IReadOnlyDictionary<string, XElement> definitions) =>
        _lists.GetValue(definitions, all => _runs.Lists(all.Where(pair => pair.Key.StartsWith(OdfShapeTextLists.KeyPrefix, StringComparison.Ordinal)).Select(pair => pair.Value)));
    private readonly OdfShapeTextRuns _runs = new(paragraphs);
    private readonly OdfDimensionLines _dimensions = new();
    private readonly OdfShapeTextRotation _textRotation = new();

    public XElement Build(ObjectElement element, ShapeObject shape, string styleName, IOdfTextStyleSink textStyles)
    {
        if (shape.Dimension is { } dimension) return _dimensions.Build(element.Bounds, _dimensions.Placed(element, shape, dimension), styleName, element.Id);
        var node = Styled(Draw + "custom-shape", element, styleName);
        if (!string.IsNullOrEmpty(shape.Text) || _runs.Formatted(shape)) node.Add(_runs.Build(shape, textStyles));

        var geometry = new XElement(Draw + "enhanced-geometry",
            new XAttribute(Draw + "type", "ooxml-" + presets.OoxmlName(shape.Shape)),
            new XAttribute(Svg + "viewBox", $"0 0 {EnhancedPathWriter.ViewBox} {EnhancedPathWriter.ViewBox}"),
            new XAttribute(Draw + "enhanced-path", _path.Write(_flattener.Flatten(_geometry.Outline(shape)))));
        if (shape.FlipHorizontal) geometry.Add(new XAttribute(Draw + "mirror-horizontal", "true"));
        if (shape.FlipVertical) geometry.Add(new XAttribute(Draw + "mirror-vertical", "true"));
        _arcs.Write(geometry, shape);
        _textRotation.Write(geometry, shape);
        new OdfExtrusion().Write(geometry, shape.Style.Extrusion);
        _computed.Write(geometry, shape, element.Bounds.Width, element.Bounds.Height);
        node.Add(geometry);
        return node;
    }

    private ObjectElement Freeform(XElement node, string id, ShapeOutline outline, string? styleName, IReadOnlyDictionary<string, XElement> definitions)
    {
        var style = styles.Read(styleName is not null && definitions.TryGetValue(styleName, out var found) ? found : null, definitions);
        return new ObjectElement
        {
            Id = id,
            Bounds = Bounds(node),
            Content = new FreeformObject
            {
                Id = id,
                Path = FreeformPath.FromOutline(outline) with { Filled = style.Fill.Kind != ShapeFillKind.None },
                Style = style,
                StyleName = styleName is not null && definitions.TryGetValue(styleName, out var automatic)
                    ? (string?)automatic.Attribute(Style + "parent-style-name")
                    : null,
            },
        };
    }

    public static readonly IReadOnlyList<XName> Primitives = [Draw + "rect", Draw + "ellipse", Draw + "circle", Draw + "line", Draw + "connector", Draw + "measure"];

    public ObjectElement? ReadPrimitive(XElement node, string id, IReadOnlyDictionary<string, XElement> definitions)
    {
        if (Read(node, id, definitions) is not { Content: ShapeObject shape } element) return null;
        if (_dimensions.Is(node))
        {
            var (bounds, dimension) = _dimensions.Read(node, shape, name => definitions.TryGetValue(name, out var style) ? style : null);
            return element with { Bounds = bounds, Content = dimension };
        }
        if (node.Name != Draw + "line" && node.Name != Draw + "connector")
        {
            var rounded = node.Name == Draw + "rect" && Centimeters((string?)node.Attribute(Draw + "corner-radius") ?? "0") > 0;
            return element with
            {
                Content = node.Name == Draw + "rect"
                    ? shape with { Shape = rounded ? ShapeKind.RoundedRectangle : ShapeKind.Rectangle }
                    : _arcs.FromEllipse(shape, node),
            };
        }

        var length = new OdfLength();
        var x1 = length.Parse((string?)node.Attribute(Svg + "x1"), Twip.Zero).Value;
        var y1 = length.Parse((string?)node.Attribute(Svg + "y1"), Twip.Zero).Value;
        var x2 = length.Parse((string?)node.Attribute(Svg + "x2"), Twip.Zero).Value;
        var y2 = length.Parse((string?)node.Attribute(Svg + "y2"), Twip.Zero).Value;
        return element with
        {
            Bounds = new DocumentRect(new Twip(Math.Min(x1, x2)), new Twip(Math.Min(y1, y2)), new Twip(Math.Abs(x2 - x1)), new Twip(Math.Abs(y2 - y1))),
            Content = shape with { Shape = ShapeKind.Line, FlipHorizontal = x2 < x1, FlipVertical = y2 < y1 },
        };
    }

    public ObjectElement? Read(XElement node, string id, IReadOnlyDictionary<string, XElement> definitions)
    {
        var geometry = node.Element(Draw + "enhanced-geometry");
        var text = paragraphs.Read(node);
        var styleName = (string?)node.Attribute(Draw + "style-name");
        if (string.IsNullOrEmpty(text) && _literal.Unknown(node) && _literal.Outline(node) is { } outline)
            return Freeform(node, id, outline, styleName, definitions);

        var bounds = Bounds(node);
        return new ObjectElement
        {
            Id = id,
            Bounds = bounds,
            Content = _computed.Apply(_textRotation.Read(_arcs.Read(_runs.Read(node, new ShapeObject
            {
                Id = id,
                Shape = presets.KindOf((string?)geometry?.Attribute(Draw + "type")),
                Text = string.IsNullOrEmpty(text) ? null : text,
                Style = new OdfExtrusion().Read(geometry, styles.Read(styleName is not null && definitions.TryGetValue(styleName, out var found) ? found : null, definitions)),
                FlipHorizontal = (string?)geometry?.Attribute(Draw + "mirror-horizontal") == "true",
                FlipVertical = (string?)geometry?.Attribute(Draw + "mirror-vertical") == "true",
                StyleName = styleName is not null && definitions.TryGetValue(styleName, out var automatic)
                    ? (string?)automatic.Attribute(Style + "parent-style-name")
                    : null,
            }, (name, family) => definitions.TryGetValue(name, out var text) && (string?)text.Attribute(Style + "family") == family ? text : null,
                ListsOf(definitions)), geometry), geometry), geometry, bounds.Width, bounds.Height),
        };
    }
}

internal sealed class DeckImageCodec(OdfImageTypes types, VectorFallback vectors, OdfImageClip clip) : DeckObjectCodec
{
    private readonly OdfPictureFrames _frames = new();

    public DeckImageCodec(OdfImageTypes types) : this(types, new VectorFallback(), new OdfImageClip(new PulseOffice.Formats.Odf.Odt.OdtMeasure()))
    {
    }

    public XElement BuildVector(ObjectElement element, string svgHref, string fallbackHref, string? styleName)
    {
        var svg = Embedded(Draw + "image", svgHref);
        svg.SetAttributeValue(Draw + "mime-type", vectors.MediaType);
        var fallback = Embedded(Draw + "image", fallbackHref);
        fallback.SetAttributeValue(Draw + "mime-type", vectors.FallbackMediaType);
        var frame = Placed(Draw + "frame", element, svg);
        frame.Add(fallback);
        if (styleName is not null) frame.Add(new XAttribute(Draw + "style-name", styleName));
        return frame;
    }

    private ObjectElement? Vector(XElement frame, string id, Func<string, byte[]?> readBytes, IReadOnlyDictionary<string, XElement>? definitions)
    {
        foreach (var image in frame.Elements(Draw + "image"))
        {
            if ((string?)image.Attribute(Xlink + "href") is not { Length: > 0 } href || new PulseOffice.Formats.LinkedFiles().IsExternal(href)) continue;
            if (readBytes(Hrefs.Normalize(href)) is not { } data || !vectors.IsSvg(data, (string?)image.Attribute(Draw + "mime-type"), href)) continue;
            var styleName = (string?)frame.Attribute(Draw + "style-name");
            var mirror = styleName is not null && definitions is not null && definitions.TryGetValue(styleName, out var style)
                ? (string?)style.Element(Style + "graphic-properties")?.Attribute(Style + "mirror") ?? string.Empty
                : string.Empty;
            var tokens = mirror.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return new ObjectElement
            {
                Id = id,
                Bounds = Bounds(frame),
                Content = vectors.Read(id, data, tokens.Any(token => token.StartsWith("horizontal", StringComparison.Ordinal)), tokens.Contains("vertical")),
            };
        }
        return null;
    }

    private readonly XName _picture = new OdfShapeVocabulary().PulseShape + "picture";

    public XElement Clipped(XElement shape, ObjectElement element, string href)
    {
        shape.Add(Embedded(_picture, href));
        if (element.Content is RasterImageObject raster
            && new OdfImageMapCodec().Build(raster.Map, new DocumentSize(element.Bounds.Width, element.Bounds.Height)) is { } map)
            shape.AddFirst(map);
        return shape;
    }

    public bool IsClipped(XElement node) => node.Element(_picture) is not null;

    public ObjectElement? ReadClipped(XElement node, string id, Func<string, byte[]?> readBytes, IReadOnlyDictionary<string, XElement>? definitions)
    {
        if ((string?)node.Element(_picture)?.Attribute(Xlink + "href") is not { Length: > 0 } href) return null;
        var frame = new XElement(Draw + "frame",
            node.Attributes(),
            node.Elements().Where(child => child.Name != _picture && child.Name != Draw + "enhanced-geometry" && child.Name != Text + "p"),
            Embedded(Draw + "image", href));
        return Read(frame, id, readBytes, definitions);
    }

    public XElement Build(ObjectElement element, string href, string? styleName)
    {
        var frame = Placed(Draw + "frame", element, Embedded(Draw + "image", href));
        if (styleName is not null) frame.Add(new XAttribute(Draw + "style-name", styleName));
        if (element.Content is RasterImageObject raster
            && new OdfImageMapCodec().Build(raster.Map, new DocumentSize(element.Bounds.Width, element.Bounds.Height)) is { } map)
            frame.Add(map);
        return frame;
    }

    public ObjectElement? Read(XElement frame, string id, Func<string, byte[]?> readBytes, IReadOnlyDictionary<string, XElement>? definitions)
    {
        if (Vector(frame, id, readBytes, definitions) is { } vector) return vector;
        if (Source(frame, readBytes) is not var (href, linkPath, data, mediaType)) return null;

        var bounds = Bounds(frame);
        var filter = ImageFilter.None;
        var tone = ImageTone.Neutral;
        string? clipped = null;
        XElement? framing = null;

        var styleName = (string?)frame.Attribute(Draw + "style-name");
        if (styleName is not null && definitions is not null && definitions.TryGetValue(styleName, out var style)
            && style.Element(Style + "graphic-properties") is { } graphic)
        {
            if ((string?)graphic.Attribute(Draw + "color-mode") == "greyscale") filter = ImageFilter.Grayscale;
            tone = new OdfImageTone().Read(graphic);
            clipped = (string?)graphic.Attribute(OdfPackage.Namespaces.Fo + "clip");
            framing = style;
        }

        var frameSize = new DocumentSize(bounds.Width, bounds.Height);
        var unclipped = new RasterImageObject { Id = id, Data = data, MediaType = mediaType };
        return new ObjectElement
        {
            Id = id,
            Bounds = bounds,
            Content = new RasterImageObject
            {
                Id = id,
                Data = data,
                MediaType = mediaType,
                LinkPath = linkPath,
                NaturalSize = new DocumentSize(bounds.Width, bounds.Height),
                Filter = filter,
                Tone = tone,
                Crop = clip.Read(clipped, unclipped, frameSize),
                Map = new OdfImageMapCodec().Read(frame, new DocumentSize(bounds.Width, bounds.Height)),
            } is var read && framing is not null ? _frames.Read(read, framing, definitions!) : read,
        };
    }

    private (string Href, string? LinkPath, byte[] Data, string MediaType)? Source(XElement frame, Func<string, byte[]?> readBytes)
    {
        var links = new PulseOffice.Formats.LinkedFiles();
        (string Href, string? LinkPath, byte[] Data, string MediaType)? first = null;
        foreach (var image in frame.Elements(Draw + "image"))
        {
            if ((string?)image.Attribute(Xlink + "href") is not { Length: > 0 } href) continue;
            var linkPath = links.IsExternal(href) ? links.ToPath(links.FromPackageHref(href)) : null;
            var data = linkPath is null ? readBytes(Hrefs.Normalize(href)) : [];
            if (data is null) continue;

            var detected = _header.MediaType(data);
            var declared = (string?)image.Attribute(Draw + "mime-type");
            var candidate = (href, linkPath, data, detected ?? (declared is { Length: > 0 } ? declared : types.MediaTypeOf(href)));
            if (linkPath is not null || detected is not null) return candidate;
            first ??= candidate;
        }
        return first;
    }

    private readonly ImageHeader _header = new();
}

internal sealed class DeckFormulaCodec(PulseOffice.Formulas.IMathMlSyntax mathml, IOdfParagraphText paragraphs) : DeckObjectCodec
{
    public XElement Build(ObjectElement element, FormulaObject formula, string href) =>
        Placed(Draw + "frame", element,
            Embedded(Draw + "object", href),
            new XElement(Draw + "image",
                new XAttribute(Draw + "mime-type", "application/vnd.oasis.opendocument.formula"),
                paragraphs.Paragraphs(formula.Expression)));

    public ObjectElement? Read(XElement frame, string id, Func<string, XDocument?> readXml)
    {
        if (frame.Element(Draw + "object") is not { } embedded) return null;

        var expression = frame.Element(Draw + "image") is { } image ? paragraphs.Read(image) : null;
        if (string.IsNullOrEmpty(expression) && (string?)embedded.Attribute(Xlink + "href") is { Length: > 0 } href
            && readXml($"{href.TrimStart('.', '/')}/content.xml")?.Root is { Name.LocalName: "math" } math)
            expression = mathml.Read(math).Source;
        return string.IsNullOrEmpty(expression)
            ? null
            : new ObjectElement { Id = id, Bounds = Bounds(frame), Content = new FormulaObject { Id = id, Expression = expression } };
    }
}

internal sealed class DeckOleCodec : DeckObjectCodec
{
    private static readonly XNamespace Media = "urn:pulseoffice:media";

    public XElement Build(ObjectElement element, PackagedObject package, string href, string? replacementHref) =>
        Placed(Draw + "frame", element,
            Embedded(Draw + "object-ole", href,
            [
                new XAttribute(Draw + "mime-type", package.MediaType),
                new XAttribute(Draw + "name", package.FileName),
                .. IconAttributes(package),
            ]),
            replacementHref is null ? null : Embedded(Draw + "image", replacementHref, new XAttribute(Draw + "mime-type", "image/png")));

    private readonly OdfEmbeddedDocuments _documents = new();

    public XElement BuildEmbedded(ObjectElement element, PackagedObject package, string href, string? replacementHref) =>
        Placed(Draw + "frame", element,
            Embedded(Draw + "object", href, [new XAttribute(Draw + "name", package.FileName), .. IconAttributes(package)]),
            replacementHref is null ? null : Embedded(Draw + "image", replacementHref, new XAttribute(Draw + "mime-type", "image/png")));

    public ObjectElement? ReadEmbedded(XElement frame, string id, Func<string, byte[]?> readBytes, Func<string, XDocument?> readXml)
    {
        if (frame.Element(Draw + "object") is not { } embedded || (string?)embedded.Attribute(Xlink + "href") is not { Length: > 0 } href) return null;
        var folder = Hrefs.Normalize(href).TrimEnd('/');
        if (folder.Length == 0 || _documents.MediaTypeOf(folder, readXml) is not { } mediaType) return null;
        if (_documents.Packed(folder, mediaType, readBytes, readXml) is not { } data) return null;
        var bounds = Bounds(frame);
        var replacement = (string?)frame.Element(Draw + "image")?.Attribute(Xlink + "href") is { Length: > 0 } picture
            ? readBytes(Hrefs.Normalize(picture))
            : null;
        return new ObjectElement
        {
            Id = id,
            Bounds = bounds,
            Content = new PackagedObject
            {
                Id = id,
                Packaged = PackagedObjectKind.File,
                Replacement = replacement is { Length: > 0 } && IsPng(replacement) ? replacement : null,
                ShownAsIcon = (string?)embedded.Attribute(Media + "shown-as-icon") == "true",
                FileName = (string?)embedded.Attribute(Draw + "name") is { Length: > 0 } name ? name : folder + Extension(mediaType),
                MediaType = mediaType,
                Data = data,
                NaturalSize = new DocumentSize(bounds.Width, bounds.Height),
            },
        };
    }

    private bool IsPng(byte[] data) => data.Length > 8 && data[0] == 0x89 && data[1] == (byte)'P' && data[2] == (byte)'N' && data[3] == (byte)'G';

    private string Extension(string mediaType) => mediaType switch
    {
        OdfPackage.MimeTypes.Spreadsheet => ".ods",
        OdfPackage.MimeTypes.Text => ".odt",
        OdfPackage.MimeTypes.Presentation => ".odp",
        _ => ".odg",
    };

    private static object[] IconAttributes(PackagedObject package) =>
        package.ShownAsIcon ? [new XAttribute(XNamespace.Xmlns + "pulsemedia", Media.NamespaceName), new XAttribute(Media + "shown-as-icon", "true")] : [];

    public ObjectElement? Read(XElement frame, string id, Func<string, byte[]?> readBytes)
    {
        var ole = frame.Element(Draw + "object-ole");
        if (ole is null || (string?)ole.Attribute(Xlink + "href") is not { } href) return null;

        var path = Hrefs.Normalize(href);
        if (readBytes(path) is not { } data) return null;

        var mediaType = (string?)ole.Attribute(Draw + "mime-type") ?? "application/octet-stream";
        var kind = mediaType.StartsWith("video/", StringComparison.Ordinal) || mediaType.StartsWith("audio/", StringComparison.Ordinal)
            ? PackagedObjectKind.Media
            : PackagedObjectKind.File;
        var bounds = Bounds(frame);
        var replacement = (string?)frame.Element(Draw + "image")?.Attribute(Xlink + "href") is { Length: > 0 } picture
            ? readBytes(Hrefs.Normalize(picture))
            : null;

        return new ObjectElement
        {
            Id = id,
            Bounds = bounds,
            Content = new PackagedObject
            {
                Id = id,
                Packaged = kind,
                Replacement = replacement,
                ShownAsIcon = (string?)ole.Attribute(Media + "shown-as-icon") == "true",
                FileName = (string?)ole.Attribute(Draw + "name") ?? path.Split('/').Last(),
                MediaType = mediaType,
                Data = data,
                NaturalSize = new DocumentSize(bounds.Width, bounds.Height),
            },
        };
    }
}
