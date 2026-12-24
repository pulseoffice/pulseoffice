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

internal sealed class OdtObjectWriter(OdtMeasure measure, OdtFrameCodec frames, OdtStyleNames names, OdfImageTypes images, OdfImageMapCodec imageMaps, OdtDrawingWriter drawings, OdtContours contours, OdfSignatureLineCodec signatures, PulseOffice.Formulas.IFormulaBaseline baselines) : OdtXml
{
    private readonly OdfImageClip _clip = new(measure);
    private readonly OdfImageTone _tones = new();
    private readonly OdfPictureFrames _frames = new();
    private readonly OdfClippedPictures _clipped = new();
    private readonly OdfCroppedPicture _cropped = new();
    private readonly OdfAspectLockMapper _aspectLocks = new();
    private readonly OdfRangeLinkCodec _rangeLinks = new();
    private readonly OdfEmbeddedDocuments _documents = new();

    private XElement? SignatureFallback(AnchoredObject item, OdtWriteSession session)
    {
        if (item.Content is not EmbeddedContent { Value: PulseOffice.Document.Forms.SignatureLineObject line }) return null;
        if (signatures.UnsignedRaster(line, item.Size) is not { } raster) return null;

        var path = $"Pictures/{Safe(item.Id)}.png";
        session.AddMedia(path, raster, signatures.RasterMediaType);
        return signatures.Fallback(path);
    }

    private XElement? OleReplacement(AnchoredObject item, OdtWriteSession session)
    {
        if (item.Content is not EmbeddedContent { Value: PackagedObject { Replacement: { Length: > 0 } picture } }) return null;

        var path = $"ObjectReplacements/{Safe(item.Id)}.png";
        session.AddMedia(path, picture.ToArray(), "image/png");
        return new XElement(Draw + "image",
            new XAttribute(Xlink + "href", path),
            new XAttribute(Xlink + "type", "simple"),
            new XAttribute(Xlink + "show", "embed"),
            new XAttribute(Xlink + "actuate", "onLoad"),
            new XAttribute(Draw + "mime-type", "image/png"));
    }

    public XElement? Write(string objectId, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks) =>
        session.Document.Objects.Find(objectId) is { } item ? Write(item, sink, session, blocks) : null;

    public XElement? Write(AnchoredObject item, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks) =>
        Linked(item, Native(item, Placed(item, sink, session, blocks), session));

    private XElement? Native(AnchoredObject item, XElement? placed, OdtWriteSession session)
    {
        if (placed is null || frames.NativeVerticalShift(item, session.Document) is not { } shift) return placed;
        if ((string?)placed.Attribute(Svg + "y") is not { } stored || measure.Twips(stored) is not { } offset) return placed;
        placed.SetAttributeValue(Svg + "y", measure.Length(offset + shift));
        placed.SetAttributeValue(Pt + "y", stored);
        return placed;
    }

    private XElement? Linked(AnchoredObject item, XElement? placed) =>
        placed is null || item.Hyperlink is not { Length: > 0 } link || item.Anchor is PageAnchor
            ? placed
            : new XElement(Draw + "a", new XAttribute(Xlink + "type", "simple"), new XAttribute(Xlink + "href", link),
                item.HyperlinkTip is { Length: > 0 } tip ? new XAttribute(Office + "title", tip) : null, placed);

    private XElement? Placed(AnchoredObject item, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        var drawing = item.Content is EmbeddedContent { Value: var drawn } && drawings.CanWrite(drawn) ? drawn : null;
        var content = drawing is null ? Content(item, sink, session, blocks) : null;
        if (content is null && drawing is null) return null;

        var anchorType = item.Anchor switch
        {
            PageAnchor => "page",
            CharacterAnchor => "char",
            AsCharacterAnchor => "as-char",
            _ => "paragraph",
        };

        var graphic = new XElement(Style + "graphic-properties",
            new XAttribute(Style + "wrap", frames.Wrap(item.Wrap)),
            new XAttribute(Style + "horizontal-pos", frames.HorizontalPosition(item.Placement.HorizontalAlign)),
            new XAttribute(Fo + "margin-left", measure.Length(item.WrapSpacing.Left)),
            new XAttribute(Fo + "margin-right", measure.Length(item.WrapSpacing.Right)),
            new XAttribute(Fo + "margin-top", measure.Length(item.WrapSpacing.Top)),
            new XAttribute(Fo + "margin-bottom", measure.Length(item.WrapSpacing.Bottom)));
        frames.WriteHorizontal(graphic, item.Placement.Horizontal);
        WriteVertical(graphic, item);
        if (item.Wrap == WrapMode.TopAndBottom) graphic.Add(new XAttribute(Pt + "wrap", "top-and-bottom"));
        if (item.InBackground) graphic.Add(new XAttribute(Style + "run-through", "background"));
        if (!item.LayoutInCell) graphic.Add(new XAttribute(Style + "flow-with-text", "false"));
        if (!item.AllowOverlap) graphic.Add(new XAttribute(Pt + "allow-overlap", "false"));
        if (item.WrapContour && item.Content is EmbeddedContent && item.Anchor is not AsCharacterAnchor) WriteContour(graphic, item, drawing is not null);
        if (item.WrapFirstParagraph) graphic.Add(new XAttribute(Style + "number-wrapped-paragraphs", "1"));
        if (contours.Mirror(item) is { } mirror) graphic.Add(new XAttribute(Style + "mirror", mirror));
        if (item.Content is TextBoxContent { Look: { } look }) frames.WriteLook(graphic, look);
        if (item.Content is EmbeddedContent { Value: RasterImageObject picture })
        {
            if (picture.Filter == ImageFilter.Grayscale) graphic.Add(new XAttribute(Draw + "color-mode", "greyscale"));
            if (picture.Crop != default) graphic.Add(new XAttribute(Fo + "clip", _clip.Write(picture, item.Size)));
            _tones.Write(graphic, picture.Tone);
            _frames.Write(graphic, picture);
            if (Clipped(picture)) WriteFill(graphic, item, picture, session);
        }
        var parentStyle = item.StyleName is null ? null : names.Encode(item.StyleName);
        if (drawing is not null)
        {
            var storyFrame = parentStyle is null && item.Content.Story is not null;
            var members = (item.Content as EmbeddedContent)?.MemberStories;
            if (drawings.Write(item, drawing, graphic, storyFrame ? names.Encode(DefaultStyleNames.Frame) : parentStyle, session,
                    (written, value) => { if (members is not null && members.TryGetValue(value.Id, out var memberStory)) Member(written, memberStory, sink, session, blocks); }) is not { } shape) return null;
            if (storyFrame) shape.SetAttributeValue(Pt + "implied-style", "true");
            shape.SetAttributeValue(Text + "anchor-type", anchorType);
            if (item.Anchor is PageAnchor anchoredPage) shape.SetAttributeValue(Text + "anchor-page-number", anchoredPage.PageNumber);
            if (item.Anchor is AsCharacterAnchor)
            {
                shape.Attribute(Svg + "x")?.Remove();
                shape.Attribute(Svg + "y")?.Remove();
                if (Raised(item) is { } raised) shape.SetAttributeValue(Svg + "y", measure.Length(raised));
            }
            shape.SetAttributeValue(Draw + "z-index", item.ZOrder);
            if (item.Content.Story is { } story) Story(shape, story, sink, session, blocks);
            if (drawing is FormControlObject) shape.SetAttributeValue(Pt + "item-id", item.Id);
            else shape.SetAttributeValue(Xml + "id", item.Id);
            if (item.Name is { } itemName) shape.SetAttributeValue(Pt + "item-name", itemName);
            return shape;
        }

        var implied = parentStyle is null;
        var drawnByShapeLayer = item.Content is EmbeddedContent { Value: PulseOffice.Document.Forms.SignatureLineObject };
        var styleName = sink.Register("graphic", parentStyle ?? (drawnByShapeLayer ? null : names.Encode(DefaultStyleNames.Graphics)), [graphic], drawnByShapeLayer ? "gr" : "fr");

        var transform = contours.Transform(item);
        var frame = new XElement(Draw + "frame",
            new XAttribute(Draw + "style-name", styleName),
            new XAttribute(Draw + "name", item.Name ?? item.Id),
            item.Name is null ? new XAttribute(Pt + "unnamed", "true") : null,
            implied ? new XAttribute(Pt + "implied-style", "true") : null,
            new XAttribute(Text + "anchor-type", anchorType),
            item.Anchor is PageAnchor page ? new XAttribute(Text + "anchor-page-number", page.PageNumber) : null,
            item.Anchor is AsCharacterAnchor ? null : new XAttribute(Svg + "x", measure.Length(item.Placement.X)),
            item.Anchor is AsCharacterAnchor ? null : new XAttribute(Svg + "y", measure.Length(item.Placement.Y)),
            transform is null ? null : new XAttribute(Draw + "transform", transform),
            new XAttribute(Svg + "width", measure.Length(item.Size.Width)),
            new XAttribute(Svg + "height", measure.Length(item.Size.Height)),
            new XAttribute(Draw + "z-index", item.ZOrder),
            Math.Abs(item.RotationDegrees) > 1e-9 ? new XAttribute(Pt + "rotation", item.RotationDegrees.ToString("0.####", CultureInfo.InvariantCulture)) : null,
            new XAttribute(Xml + "id", item.Id),
            content,
            SignatureFallback(item, session),
            OleReplacement(item, session));

        if (item.Content is EmbeddedContent { Value: RasterImageObject mapped } && imageMaps.Build(mapped.Map, item.Size) is { } map)
            frame.Add(map);
        if (item.Content is EmbeddedContent { Value: var embedded })
        {
            if (embedded.Title is { } title) frame.Add(new XElement(Svg + "title", title));
            if (embedded.Description is { } description) frame.Add(new XElement(Svg + "desc", description));
            if (embedded is PulseOffice.Document.Forms.SignatureLineObject signatureLine) frame.Add(signatures.Element(signatureLine));
            _aspectLocks.Write(frame, embedded);
            _rangeLinks.Mark(frame, embedded);
        }
        if (contours.Write(item) is { } polygon) frame.Add(polygon);
        return item.Content is EmbeddedContent { Value: RasterImageObject shown } && Clipped(shown)
            ? _clipped.Shaped(frame, shown.Clip, item.FlipHorizontal, item.FlipVertical)
            : frame;
    }

    private bool Clipped(RasterImageObject picture) => picture.Clip != PulseOffice.Drawing.Shapes.ShapeKind.Rectangle && picture.LinkPath is not { Length: > 0 };

    private string Stored(AnchoredObject item, RasterImageObject image, OdtWriteSession session) =>
        session.SharedMedia($"Pictures/{Safe(item.Id)}.{images.Extension(image.MediaType)}", image.Data.ToArray(), image.MediaType);

    private void WriteFill(XElement graphic, AnchoredObject item, RasterImageObject picture, OdtWriteSession session)
    {
        var deck = session.Drawing.Deck;
        var shown = Stored(item, picture, session);
        if (_cropped.Png(picture, item.Size, deck.Vectors) is { } visible)
            shown = session.SharedMedia($"Pictures/{Safe(item.Id)}-cropped.png", visible, deck.Vectors.FallbackMediaType);
        deck.ShapeStyles.WriteLinkedPicture(graphic, shown);
        if (graphic.Attribute(Draw + "stroke") is null) graphic.SetAttributeValue(Draw + "stroke", "none");
    }

    private Twip? Raised(AnchoredObject item)
    {
        if (item is not { Anchor: AsCharacterAnchor, Content: EmbeddedContent { Value: FormulaObject formula } }) return null;
        var height = item.Size.Height.Value;
        var descent = (int)Math.Round(height * baselines.DescentShare(formula.Expression, formula.FontSize));
        return descent <= 0 || descent >= height ? null : new Twip(descent - height);
    }

    private void WriteVertical(XElement graphic, AnchoredObject item)
    {
        if (item.Anchor is not AsCharacterAnchor)
        {
            graphic.SetAttributeValue(Style + "vertical-pos", frames.VerticalPosition(item.Placement.VerticalAlign));
            frames.WriteVertical(graphic, item.Placement.Vertical);
            return;
        }
        graphic.SetAttributeValue(Style + "vertical-pos", Raised(item) is null ? "top" : "from-top");
        graphic.SetAttributeValue(Style + "vertical-rel", "baseline");
        if (item.Placement.Vertical != VerticalRelation.Paragraph) graphic.SetAttributeValue(Pt + "floating-vertical-rel", item.Placement.Vertical.ToString());
        if (item.Placement.VerticalAlign != ObjectAlignment.None) graphic.SetAttributeValue(Pt + "floating-vertical-pos", item.Placement.VerticalAlign.ToString());
    }

    private void WriteContour(XElement graphic, AnchoredObject item, bool drawn)
    {
        if (drawn || item.Contour is { Points.Count: >= 3 })
            graphic.Add(new XAttribute(Style + "wrap-contour", "true"), new XAttribute(Style + "wrap-contour-mode", item.WrapInsideContour ? "full" : "outside"));
        else graphic.Add(new XAttribute(Pt + "wrap-contour", "true"));
        if (item.WrapInsideContour) graphic.Add(new XAttribute(Pt + "wrap-inside-contour", "true"));
    }

    private XElement? Content(AnchoredObject item, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        switch (item.Content)
        {
            case TextBoxContent box:
                var textBox = new XElement(Draw + "text-box");
                if (box.AutoGrowHeight) textBox.Add(new XAttribute(Fo + "min-height", measure.Length(item.Size.Height)));
                if (box.NextFrameName is { } next) textBox.Add(new XAttribute(Draw + "chain-next-name", next));
                blocks.Write(textBox, box.Content.Blocks, sink, session);
                return textBox;
            case EmbeddedContent { Value: RasterImageObject image }:
                string href;
                if (image.LinkPath is { Length: > 0 } linked) href = new LinkedFiles().ToPackageHref(new LinkedFiles().ToHref(linked));
                else href = Stored(item, image, session);
                return new XElement(Draw + "image",
                    new XAttribute(Xlink + "href", href),
                    new XAttribute(Xlink + "type", "simple"),
                    new XAttribute(Xlink + "show", "embed"),
                    new XAttribute(Xlink + "actuate", "onLoad"),
                    new XAttribute(Draw + "mime-type", image.MediaType),
                    new XAttribute(Pt + "object-id", image.Id),
                    image.PixelWidth > 0 ? new XAttribute(Pt + "pixel-width", image.PixelWidth) : null,
                    image.PixelHeight > 0 ? new XAttribute(Pt + "pixel-height", image.PixelHeight) : null,
                    image.Name is { } name ? new XAttribute(Pt + "object-name", name) : null,
                    new XAttribute(Pt + "natural-width", image.NaturalSize.Width.Value),
                    new XAttribute(Pt + "natural-height", image.NaturalSize.Height.Value));
            case EmbeddedContent { Value: PulseOffice.Document.Forms.SignatureLineObject line }:
                var signaturePath = $"Pictures/{Safe(item.Id)}.svg";
                session.AddMedia(signaturePath, signatures.UnsignedImage(line, item.Size), OdfSignatureLineCodec.MediaType);
                return new XElement(Draw + "image",
                    new XAttribute(Xlink + "href", signaturePath),
                    new XAttribute(Xlink + "type", "simple"),
                    new XAttribute(Xlink + "show", "embed"),
                    new XAttribute(Xlink + "actuate", "onLoad"),
                    new XAttribute(Draw + "mime-type", OdfSignatureLineCodec.MediaType),
                    new XAttribute(Pt + "object-id", line.Id));
            case EmbeddedContent { Value: PackagedObject embedded } when _documents.Embeds(embedded) && _documents.Unpacked(embedded.Data) is { } parts:
                return new XElement(Draw + "object",
                    new XAttribute(Xlink + "href", session.Drawing.Deck.AddDocument("Object", parts.Content, parts.MediaType, parts.Files)),
                    new XAttribute(Xlink + "type", "simple"),
                    new XAttribute(Xlink + "show", "embed"),
                    new XAttribute(Xlink + "actuate", "onLoad"),
                    new XAttribute(Pt + "object-id", embedded.Id),
                    new XAttribute(Pt + "file-name", embedded.FileName),
                    embedded.ShownAsIcon ? new XAttribute(Pt + "shown-as-icon", "true") : null);
            case EmbeddedContent { Value: PackagedObject packaged }:
                var path = $"Objects/{Safe(item.Id)}/{packaged.FileName}";
                session.AddMedia(path, packaged.Data.ToArray(), packaged.MediaType);
                return new XElement(Draw + "object-ole",
                    new XAttribute(Xlink + "href", path),
                    new XAttribute(Xlink + "type", "simple"),
                    new XAttribute(Draw + "mime-type", packaged.MediaType),
                    new XAttribute(Pt + "object-id", packaged.Id),
                    new XAttribute(Pt + "file-name", packaged.FileName),
                    new XAttribute(Pt + "packaged", packaged.Packaged == PackagedObjectKind.Media ? "media" : "file"),
                    packaged.ShownAsIcon ? new XAttribute(Pt + "shown-as-icon", "true") : null);
            default:
                return null;
        }
    }

    private void Member(XElement shape, BlockContainer story, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        if (story.Blocks.All(block => block is ParagraphBlock))
        {
            Story(shape, story, sink, session, blocks);
            return;
        }
        shape.Elements().Where(child => child.Name.Namespace != Svg).Remove();
        var box = new XElement(Draw + "text-box");
        blocks.Write(box, story.Blocks, sink, session);
        shape.Name = Draw + "frame";
        shape.Add(box);
    }

    private void Story(XElement shape, BlockContainer story, OdtStyleSink sink, OdtWriteSession session, IOdtBlockWriter blocks)
    {
        shape.Elements().Where(child => child.Name == Text + "p" || child.Name == Text + "list" || child.Name == Text + "h").Remove();
        var holder = new XElement(shape.Name);
        blocks.Write(holder, story.Blocks, sink, session);
        if (shape.Element(Draw + "enhanced-geometry") is { } geometry) geometry.AddBeforeSelf(holder.Elements());
        else shape.Add(holder.Elements());
    }

    private string Safe(string id) => new([.. id.Select(c => char.IsLetterOrDigit(c) ? c : '_')]);
}
