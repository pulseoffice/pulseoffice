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



public sealed record DocxGraphic(AnchoredContent Content, string? Name, string? Description, double Rotation)
{
    public bool FlipHorizontal { get; init; }

    public bool FlipVertical { get; init; }
}

public abstract class DocxGraphicCodec
{

    public abstract string Uri { get; }

    public abstract bool Writes(AnchoredContent content);

    public abstract OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks);

    public abstract bool Reads(OpenXmlElement root);

    public abstract DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id);

    public virtual DocxGraphic? ReadMember(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id) => Read(root, context, blocks, id);

    protected A.Transform2D Transform(AnchoredObject item)
    {
        var transform = new A.Transform2D(
            new A.Offset { X = 0, Y = 0 },
            new A.Extents { Cx = item.Size.Width.Value * PulseOffice.Foundation.Units.Emu.PerTwip, Cy = item.Size.Height.Value * PulseOffice.Foundation.Units.Emu.PerTwip });
        if (item.RotationDegrees != 0) transform.Rotation = (int)Math.Round(item.RotationDegrees * 60000);
        if (item.FlipHorizontal) transform.HorizontalFlip = true;
        if (item.FlipVertical) transform.VerticalFlip = true;
        return transform;
    }

    protected double Rotation(A.Transform2D? transform) => (transform?.Rotation?.Value ?? 0) / 60000.0;

    protected WPS.WordprocessingShape Shape(string? name, OpenXmlElement properties)
    {
        var shape = new WPS.WordprocessingShape();
        if (name is not null) shape.Append(new WPS.NonVisualDrawingProperties { Id = 0U, Name = name });
        shape.Append(new WPS.NonVisualDrawingShapeProperties());
        shape.Append(properties);
        return shape;
    }

    protected string? NameOf(OpenXmlElement root) => root.GetFirstChild<WPS.NonVisualDrawingProperties>()?.Name?.Value;
}

public sealed class DocxPictureCodec(OoxmlImageTypes types, ImageHeader header, VectorFallback vectors) : DocxGraphicCodec
{
    private readonly DrawingML.DrawingDuotone _duotones = new();
    private readonly DrawingML.DrawingImageTone _tones = new();
    private readonly DrawingML.DrawingAspectLock _aspect = new();
    private readonly DrawingML.OoxmlSvgBlip _svgBlips = new();

    public DocxPictureCodec(OoxmlImageTypes types, ImageHeader header) : this(types, header, new VectorFallback())
    {
    }

    public override string Uri => "http://schemas.openxmlformats.org/drawingml/2006/picture";

    public override bool Writes(AnchoredContent content) => content is EmbeddedContent { Value: RasterImageObject or VectorGraphicObject };

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        if (((EmbeddedContent)item.Content).Value is VectorGraphicObject vector) return Vector(item, vector, context);
        var image = (RasterImageObject)((EmbeddedContent)item.Content).Value;
        var blip = Blip(image, context);
        _tones.Write(blip, image.Tone);
        if (image.Filter == ImageFilter.Grayscale) blip.Append(new A.Grayscale());
        _duotones.Write(blip, image.Duotone);
        var fill = new PIC.BlipFill(blip);
        if (image.Crop != default)
            fill.Append(new A.SourceRectangle { Left = Percent(image.Crop.Left), Top = Percent(image.Crop.Top), Right = Percent(image.Crop.Right), Bottom = Percent(image.Crop.Bottom) });
        fill.Append(new A.Stretch(new A.FillRectangle()));
        var properties = new PIC.ShapeProperties(Transform(item), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle });
        _frames.Write(properties, image);
        return new PIC.Picture(
            new PIC.NonVisualPictureProperties(
                new PIC.NonVisualDrawingProperties { Id = 0U, Name = item.Name ?? string.Empty },
                new PIC.NonVisualPictureDrawingProperties(new A.PictureLocks { NoChangeAspect = image.LocksAspectRatio })),
            fill,
            properties);
    }

    private A.Blip Blip(RasterImageObject image, DocxWriteContext context)
    {
        if (image.LinkPath is { Length: > 0 } linked)
            return new A.Blip { Link = context.Part.AddExternalRelationship(ImageRelationship, _targets.Of(_links.ToHref(linked))).Id };
        return new A.Blip { Embed = context.SharedImage(types.PartOf(image.MediaType), image.Data.Span) };
    }

    private RasterImageObject? Linked(A.Blip? blip, DocxReadContext context, string id) =>
        blip?.Link?.Value is { } link && _externals.Of(context.Part, link) is { } external
        && _links.ToPath(external.Uri.OriginalString) is { Length: > 0 } path
            ? new RasterImageObject
            {
                Id = id,
                Data = ReadOnlyMemory<byte>.Empty,
                MediaType = types.MediaTypeOf(path),
                LinkPath = path,
                Filter = blip.GetFirstChild<A.Grayscale>() is not null ? ImageFilter.Grayscale : ImageFilter.None,
                Duotone = _duotones.Read(blip),
                Tone = _tones.Read(blip),
            }
            : null;

    private const string ImageRelationship = "http://schemas.openxmlformats.org/officeDocument/2006/relationships/image";
    private readonly LinkedFiles _links = new();
    private readonly ExternalTargetUris _targets = new();
    private readonly ExternalRelationshipIndex _externals = new();

    private PIC.Picture Vector(AnchoredObject item, VectorGraphicObject vector, DocxWriteContext context)
    {
        var svg = vectors.Svg(vector);
        var transform = Transform(item);
        if (vector.FlipHorizontal) transform.HorizontalFlip = true;
        if (vector.FlipVertical) transform.VerticalFlip = true;
        return new PIC.Picture(
            new PIC.NonVisualPictureProperties(
                new PIC.NonVisualDrawingProperties { Id = 0U, Name = item.Name ?? string.Empty },
                new PIC.NonVisualPictureDrawingProperties(new A.PictureLocks { NoChangeAspect = vector.LocksAspectRatio })),
            new PIC.BlipFill(_svgBlips.Blip(context.Part, svg, vectors.Png(svg, item.Size)), new A.Stretch(new A.FillRectangle())),
            new PIC.ShapeProperties(transform, new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }));
    }

    private readonly DrawingPictureFrames _frames = new();

    public override bool Reads(OpenXmlElement root) => root is PIC.Picture;

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id)
    {
        if (root is not PIC.Picture picture) return null;
        var blip = picture.BlipFill?.Blip;
        if (blip is not null && _svgBlips.Svg(blip, context.Part) is { } svg)
        {
            var transform = picture.ShapeProperties?.Transform2D;
            return new DocxGraphic(new EmbeddedContent(_aspect.Apply(vectors.Read(id, svg, false, false), picture)),
                picture.NonVisualPictureProperties?.NonVisualDrawingProperties?.Name?.Value is { Length: > 0 } vectorName ? vectorName : null, null, Rotation(transform))
            {
                FlipHorizontal = transform?.HorizontalFlip?.Value ?? false,
                FlipVertical = transform?.VerticalFlip?.Value ?? false,
            };
        }
        var crop = picture.BlipFill?.SourceRectangle is { } source
            ? (Fraction(source.Left), Fraction(source.Top), Fraction(source.Right), Fraction(source.Bottom))
            : default;
        if (blip?.Embed?.Value is not { } embed || !context.Part.TryGetPartById(embed, out var found) || found is not ImagePart part)
            return Linked(blip, context, id) is { } linkedImage
                ? new DocxGraphic(new EmbeddedContent(_aspect.Apply(linkedImage with { Crop = crop }, picture)), picture.NonVisualPictureProperties?.NonVisualDrawingProperties?.Name?.Value is { Length: > 0 } linkedName ? linkedName : null, null,
                    Rotation(picture.ShapeProperties?.Transform2D))
                {
                    FlipHorizontal = picture.ShapeProperties?.Transform2D?.HorizontalFlip?.Value ?? false,
                    FlipVertical = picture.ShapeProperties?.Transform2D?.VerticalFlip?.Value ?? false,
                }
                : null;
        using var stream = part.GetStream();
        using var buffer = new MemoryStream();
        stream.CopyTo(buffer);
        var bytes = buffer.ToArray();
        var pixels = header.Size(bytes);
        var image = new RasterImageObject
        {
            Id = id,
            Data = bytes,
            PixelWidth = pixels?.Width ?? 0,
            PixelHeight = pixels?.Height ?? 0,
            MediaType = part.ContentType,
            Filter = blip.GetFirstChild<A.Grayscale>() is not null ? ImageFilter.Grayscale : ImageFilter.None,
            Duotone = _duotones.Read(blip),
            Tone = _tones.Read(blip),
            Crop = crop,
        };
        image = _frames.Read(image, picture.ShapeProperties);
        return new DocxGraphic(new EmbeddedContent(_aspect.Apply(image, picture)), picture.NonVisualPictureProperties?.NonVisualDrawingProperties?.Name?.Value is { Length: > 0 } pictureName ? pictureName : null, null,
            Rotation(picture.ShapeProperties?.Transform2D))
        {
            FlipHorizontal = picture.ShapeProperties?.Transform2D?.HorizontalFlip?.Value ?? false,
            FlipVertical = picture.ShapeProperties?.Transform2D?.VerticalFlip?.Value ?? false,
        };
    }

    private int Percent(double fraction) => (int)Math.Round(Math.Clamp(fraction, 0, 1) * 100000);

    private double Fraction(Int32Value? value) => (value?.Value ?? 0) / 100000.0;
}
