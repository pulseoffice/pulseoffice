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

internal sealed class OdtObjectReader(OdtMeasure measure, OdtFrameCodec frames, OdfImageTypes images, OdfImageMapCodec imageMaps, OdtDrawingReader drawings, OdtContours contours, OdfSignatureLineCodec signatures, PulseOffice.Drawing.Assets.ImageHeader header) : OdtXml
{
    private readonly OdfEmbeddedDocuments _documents = new();

    private readonly OdfRangeLinkCodec _rangeLinks = new();

    private readonly OdfImageClip _clip = new(measure);
    private readonly OdfImageTone _tones = new();
    private readonly OdfPictureFrames _frames = new();
    private readonly OdfClippedPictures _clipped = new();
    private readonly OdfAspectLockMapper _aspectLocks = new();

    public bool Handles(XElement element) => element.Name == Draw + "frame" || element.Name == Draw + "a" || drawings.Handles(element);

    public void ReadTopLevel(XElement element, OdtReadContext context, OdtBlockReader blocks) => Read(element, null, context, blocks);

    private readonly IReadOnlySet<string> _plainTextElements = new HashSet<string>(StringComparer.Ordinal)
    {
        "p", "h", "span", "s", "tab", "line-break", "soft-page-break", "bookmark", "bookmark-start", "bookmark-end", "list", "list-item",
    };

    private readonly IReadOnlySet<string> _rectangles = new HashSet<string>(StringComparer.Ordinal) { "rectangle", "ooxml-rect", "rect" };

    private readonly IReadOnlySet<string> _visibleFills = new HashSet<string>(StringComparer.Ordinal) { "solid", "gradient", "hatch", "bitmap" };

    private bool CaptionRectangle(XElement shape, XElement? graphic, OdtReadContext context) =>
        !context.Ours && !_visibleFills.Contains((string?)graphic?.Attribute(Draw + "fill") ?? "none") && RectangleWithRichText(shape);

    private bool RectangleWithRichText(XElement shape) =>
        _rectangles.Contains((string?)shape.Element(Draw + "enhanced-geometry")?.Attribute(Draw + "type") ?? string.Empty)
        && shape.Elements().Where(child => child.Name == Text + "p" || child.Name == Text + "list" || child.Name == Text + "h").DescendantsAndSelf()
            .Any(element => element.Name.Namespace == Draw || element.Name.LocalName == "table" || element.Name.Namespace == Text && !_plainTextElements.Contains(element.Name.LocalName));

    public string? Read(XElement element, string? paragraphId, OdtReadContext context, OdtBlockReader blocks)
    {
        var frame = element.Name == Draw + "a" ? element.Element(Draw + "frame") ?? element.Elements().FirstOrDefault(drawings.Handles) : element;
        if (frame is null) return null;
        frame = _clipped.Framed(frame);

        var anchorType = (string?)frame.Attribute(Text + "anchor-type") ?? "paragraph";
        ObjectAnchor anchor = anchorType switch
        {
            "page" => new PageAnchor(measure.Integer((string?)frame.Attribute(Text + "anchor-page-number")) ?? 1),
            "char" when paragraphId is not null => new CharacterAnchor(paragraphId),
            "as-char" when paragraphId is not null => new AsCharacterAnchor(paragraphId),
            _ when paragraphId is not null => new ParagraphAnchor(paragraphId),
            _ => new PageAnchor(measure.Integer((string?)frame.Attribute(Text + "anchor-page-number")) ?? 1),
        };

        var height = measure.Twips((string?)frame.Attribute(Svg + "height"))
            ?? measure.Twips((string?)frame.Element(Draw + "text-box")?.Attribute(Fo + "min-height"))
            ?? measure.Twips((string?)frame.Attribute(Fo + "min-height"))
            ?? Twip.Zero;
        var size = new DocumentSize(Length(frame, "width"), height);
        var style = context.Automatic.Find("graphic", (string?)frame.Attribute(Draw + "style-name"));
        var graphic = context.Automatic.GraphicPlacement((string?)frame.Attribute(Draw + "style-name"));
        var placement = new ObjectPlacement(Length(frame, "x"), Length(frame, "y"));
        var rotation = double.TryParse((string?)frame.Attribute(Pt + "rotation"), NumberStyles.Float, CultureInfo.InvariantCulture, out var stored) ? stored : 0;
        if (frame.Name == Draw + "frame" && contours.Transform(frame, size) is { } transformed)
        {
            if (frame.Attribute(Pt + "rotation") is null) rotation = transformed.Rotation;
            placement = new ObjectPlacement(transformed.X, transformed.Y);
        }
        var shapeChain = (string?)graphic?.Attribute(Draw + "chain-next-name");
        var shapeBox = frame.Name == Draw + "custom-shape" && (shapeChain is not null || context.Automatic.ChainTargets.Contains((string?)frame.Attribute(Draw + "name") ?? string.Empty) || CaptionRectangle(frame, graphic, context));
        var drawn = shapeBox ? null : frame.Element(Draw + "text-box") is null && frame.Element(Draw + "image") is null || frame.Element(Draw + "object") is not null || frame.Name != Draw + "frame"
            ? drawings.Read(frame, context.Document.NextId("drw_"), context, holder => new BlockContainer(blocks.Read(holder, context)))
            : null;
        AnchoredContent? content;
        if (drawn is not null)
        {
            content = drawn.Content is PulseOffice.Drawing.Shapes.ShapeObject shape && frame.Elements().Any(child => child.Name == Text + "p" || child.Name == Text + "list" || child.Name == Text + "h")
                ? new EmbeddedContent(shape with { Text = null }, new BlockContainer(blocks.Read(frame, context)))
                : drawn.Content is PulseOffice.Drawing.Freeform.FreeformObject && frame.Elements().Any(child => child.Name == Text + "p" || child.Name == Text + "list" || child.Name == Text + "h")
                    ? new EmbeddedContent(drawn.Content, new BlockContainer(blocks.Read(frame, context)))
                    : new EmbeddedContent(drawn.Content, null, drawn.Stories);
            size = new DocumentSize(drawn.Bounds.Width, drawn.Bounds.Height);
            placement = new ObjectPlacement(drawn.Bounds.Left, drawn.Bounds.Top);
            rotation = drawn.Rotation;
        }
        else if (shapeBox)
        {
            content = new TextBoxContent(new BlockContainer(blocks.Read(frame, context))) { AutoGrowHeight = false, NextFrameName = shapeChain };
            placement = new ObjectPlacement(Length(frame, "x"), Length(frame, "y"));
        }
        else content = Content(frame, size, context, blocks);
        if (content is EmbeddedContent { Value: RasterImageObject picture })
            content = new EmbeddedContent(picture with
            {
                Filter = (string?)graphic?.Attribute(Draw + "color-mode") == "greyscale" ? ImageFilter.Grayscale : picture.Filter,
                Crop = _clip.Read((string?)graphic?.Attribute(Fo + "clip"), picture, size),
                Tone = _tones.Read(graphic),
                Map = imageMaps.Read(frame, size),
            } is var read && graphic?.Attribute(Draw + "stroke") is not null ? _frames.Read(read, graphic) : read);
        if (content is null) return null;
        if (content is EmbeddedContent locking) content = locking.With(_aspectLocks.Read(locking.Value, frame));
        if (content is TextBoxContent box) box.Look = frames.ReadLook(graphic);

        var id = context.Id((string?)frame.Attribute(Xml + "id") ?? (string?)frame.Attribute(Pt + "item-id"), "obj");
        var item = new AnchoredObject(id, anchor, content, size)
        {
            Name = drawn is not null ? (string?)frame.Attribute(Pt + "item-name") ?? (context.Ours ? null : (string?)frame.Attribute(Draw + "name")) : (string?)frame.Attribute(Pt + "unnamed") == "true" ? null : (string?)frame.Attribute(Draw + "name"),
            ZOrder = measure.Integer((string?)frame.Attribute(Draw + "z-index")) ?? 0,
            RotationDegrees = rotation,
            Placement = placement with
            {
                Y = measure.Twips((string?)frame.Attribute(Pt + "y")) ?? (anchor is AsCharacterAnchor ? Twip.Zero : placement.Y),
                Horizontal = frames.ReadHorizontal(graphic) ?? HorizontalRelation.Paragraph,
                Vertical = anchor is AsCharacterAnchor ? Stored(graphic, "floating-vertical-rel", VerticalRelation.Paragraph) : frames.ReadVertical(graphic) ?? VerticalRelation.Paragraph,
                HorizontalAlign = frames.HorizontalPosition((string?)graphic?.Attribute(Style + "horizontal-pos")),
                VerticalAlign = anchor is AsCharacterAnchor ? Stored(graphic, "floating-vertical-pos", ObjectAlignment.None) : frames.VerticalPosition((string?)graphic?.Attribute(Style + "vertical-pos")),
            },
            Wrap = frames.Wrap((string?)graphic?.Attribute(Style + "wrap") ?? "parallel", (string?)graphic?.Attribute(Pt + "wrap") == "top-and-bottom"),
            WrapSpacing = new Margins(
                measure.Twips((string?)graphic?.Attribute(Fo + "margin-left")) ?? Twip.Zero,
                measure.Twips((string?)graphic?.Attribute(Fo + "margin-top")) ?? Twip.Zero,
                measure.Twips((string?)graphic?.Attribute(Fo + "margin-right")) ?? Twip.Zero,
                measure.Twips((string?)graphic?.Attribute(Fo + "margin-bottom")) ?? Twip.Zero),
            InBackground = (string?)graphic?.Attribute(Style + "run-through") == "background",
            LayoutInCell = (string?)graphic?.Attribute(Style + "flow-with-text") != "false",
            AllowOverlap = (string?)graphic?.Attribute(Pt + "allow-overlap") != "false",
            WrapContour = (string?)graphic?.Attribute(Style + "wrap-contour") == "true" || (string?)graphic?.Attribute(Pt + "wrap-contour") == "true",
            WrapInsideContour = (string?)graphic?.Attribute(Pt + "wrap-inside-contour") == "true" || !context.Ours && (string?)graphic?.Attribute(Style + "wrap-contour") == "true" && (string?)graphic?.Attribute(Style + "wrap-contour-mode") == "full",
            WrapFirstParagraph = (string?)graphic?.Attribute(Style + "number-wrapped-paragraphs") == "1",
            FlipHorizontal = contours.Horizontal((string?)graphic?.Attribute(Style + "mirror")),
            FlipVertical = contours.Vertical((string?)graphic?.Attribute(Style + "mirror")),
            Contour = contours.Read(frame),
            Hyperlink = element.Name == Draw + "a" && (string?)element.Attribute(Xlink + "href") is { Length: > 0 } link ? link : null,
            HyperlinkTip = element.Name == Draw + "a" && (string?)element.Attribute(Office + "title") is { Length: > 0 } title ? title : null,
            StyleName = (string?)frame.Attribute(Pt + "implied-style") == "true" ? null : style is null
                ? ((string?)frame.Attribute(Draw + "style-name") is { } named ? context.StyleNames.Resolve(named) : null)
                : (string?)style.Attribute(Style + "parent-style-name") is { } parent ? context.StyleNames.Resolve(parent) : null,
        };
        if (item.FlipHorizontal && Math.Abs(item.RotationDegrees - 180) < 0.01)
        {
            item.FlipHorizontal = false;
            item.FlipVertical = !item.FlipVertical;
            item.RotationDegrees = 0;
        }
        context.Document.Objects.Add(item);
        return anchor is CharacterAnchor or AsCharacterAnchor ? id : null;
    }

    private T Stored<T>(XElement? graphic, string name, T fallback) where T : struct, Enum =>
        Enum.TryParse<T>((string?)graphic?.Attribute(Pt + name), out var value) && Enum.IsDefined(value) ? value : fallback;

    private Twip Length(XElement frame, string name) => measure.Twips((string?)frame.Attribute(Svg + name)) ?? Twip.Zero;

    private AnchoredContent? Content(XElement frame, DocumentSize size, OdtReadContext context, OdtBlockReader blocks)
    {
        if (frame.Element(Draw + "text-box") is { } box)
            return new TextBoxContent(new BlockContainer(blocks.Read(box, context)))
            {
                AutoGrowHeight = box.Attribute(Fo + "min-height") is not null,
                NextFrameName = (string?)box.Attribute(Draw + "chain-next-name") is { Length: > 0 } next ? next : null,
            };

        var title = (string?)frame.Element(Svg + "title");
        var description = (string?)frame.Element(Svg + "desc");

        if (frame.Element(Draw + "object-ole") is { } ole && (string?)ole.Attribute(Xlink + "href") is { Length: > 0 } olePath
            && context.ReadBytes(olePath.TrimStart('.', '/')) is { } bytes)
        {
            return new EmbeddedContent(new PackagedObject
            {
                Id = (string?)ole.Attribute(Pt + "object-id") ?? context.Document.NextId("ole"),
                FileName = (string?)ole.Attribute(Pt + "file-name") ?? Path.GetFileName(olePath),
                MediaType = (string?)ole.Attribute(Draw + "mime-type") ?? "application/octet-stream",
                Data = bytes,
                Replacement = (string?)frame.Element(Draw + "image")?.Attribute(Xlink + "href") is { Length: > 0 } picture ? context.ReadBytes(picture.TrimStart('.', '/')) : null,
                Packaged = (string?)ole.Attribute(Pt + "packaged") == "media" ? PackagedObjectKind.Media : PackagedObjectKind.File,
                ShownAsIcon = (string?)ole.Attribute(Pt + "shown-as-icon") == "true",
                Title = title,
                Description = description,
            });
        }

        if (frame.Element(Draw + "object") is { } embedded && (string?)embedded.Attribute(Xlink + "href") is { Length: > 0 } folderHref
            && folderHref.TrimStart('.', '/').TrimEnd('/') is { Length: > 0 } folder
            && _documents.MediaTypeOf(folder, context.ReadXml) is { } documentType
            && _documents.Packed(folder, documentType, context.ReadBytes, context.ReadXml) is { } packed)
        {
            return new EmbeddedContent(new PackagedObject
            {
                Id = (string?)embedded.Attribute(Pt + "object-id") ?? context.Document.NextId("ole"),
                FileName = (string?)embedded.Attribute(Pt + "file-name") ?? (string?)embedded.Attribute(Draw + "name") ?? folder,
                MediaType = documentType,
                Data = packed,
                Replacement = (string?)frame.Element(Draw + "image")?.Attribute(Xlink + "href") is { Length: > 0 } shown ? context.ReadBytes(shown.TrimStart('.', '/')) : null,
                ShownAsIcon = (string?)embedded.Attribute(Pt + "shown-as-icon") == "true",
                Title = title,
                Description = description,
            });
        }

        if (signatures.Read(frame, (string?)frame.Element(Draw + "image")?.Attribute(Pt + "object-id") ?? context.Document.NextId("sig")) is { } signatureLine)
            return new EmbeddedContent(signatureLine);

        if (frame.Element(Draw + "image") is { } unstored && (string?)unstored.Attribute(Xlink + "href") is not { Length: > 0 }
            && unstored.Element(Office + "binary-data") is null && frame.Element(Draw + "object") is null && frame.Element(Draw + "object-ole") is null)
            context.Losses.Add(OdtReadLosses.MissingPictures);

        if (frame.Element(Draw + "image") is { } image && (string?)image.Attribute(Xlink + "href") is { Length: > 0 } href)
        {
            var external = new LinkedFiles().IsExternal(href);
            var data = external ? null : context.ReadBytes(href.TrimStart('.', '/'));
            if (!external && data is null)
            {
                context.Losses.Add(OdtReadLosses.MissingPictures);
                return null;
            }
            var natural = measure.Integer((string?)image.Attribute(Pt + "natural-width")) is { } w && measure.Integer((string?)image.Attribute(Pt + "natural-height")) is { } h
                ? new DocumentSize(new Twip(w), new Twip(h))
                : (DocumentSize?)null;
            if (!external && drawings.Vector(image, data!, title, description, context) is { } vector) return new EmbeddedContent(_rangeLinks.Read(vector, frame));
            var pixels = data is null ? null : header.Size(data);
            var raster = new RasterImageObject
            {
                Id = (string?)image.Attribute(Pt + "object-id") ?? context.Document.NextId("img"),
                Data = data ?? [],
                MediaType = (string?)image.Attribute(Draw + "mime-type") is { Length: > 0 } mime && mime.StartsWith("image/", StringComparison.Ordinal) ? mime : images.MediaTypeOf(href),
                PixelWidth = measure.Integer((string?)image.Attribute(Pt + "pixel-width")) ?? pixels?.Width ?? 0,
                PixelHeight = measure.Integer((string?)image.Attribute(Pt + "pixel-height")) ?? pixels?.Height ?? 0,
                LinkPath = external ? new LinkedFiles().ToPath(new LinkedFiles().FromPackageHref(href)) : null,
                Name = (string?)image.Attribute(Pt + "object-name"),
                Title = title,
                Description = description,
            };
            if (natural is { } n) raster = raster with { NaturalSize = n };
            return new EmbeddedContent(_rangeLinks.Read(raster, frame));
        }

        if (frame.Element(Draw + "object") is not null || frame.Element(Draw + "object-ole") is not null) context.Losses.Add(OdtReadLosses.UnreadObjects);
        return null;
    }
}
