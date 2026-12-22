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



public sealed class DocxGroupCodec(IReadOnlyList<DocxGraphicCodec> leaves, OoxmlVectorPaths paths, IPortableObjects portable, IGroupStories groupStories, DocxGroupMemberLinks memberLinks) : DocxGraphicCodec
{
    private const string VectorPrefix = "pulsevector#";

    public override string Uri => "http://schemas.microsoft.com/office/word/2010/wordprocessingGroup";

    public override bool Writes(AnchoredContent content) =>
        content is EmbeddedContent { Value: VectorGraphicObject } || content is EmbeddedContent { Value: ShapeGroupObject group } && Writable(group);

    public bool Complete(AnchoredContent content) =>
        content is not EmbeddedContent { Value: ShapeGroupObject group } || Whole(group);

    private bool Writable(ShapeGroupObject group) =>
        group.Children.Any(child => child.Content is ShapeGroupObject nested ? Writable(nested) : Leaf(child.Content) is not null);

    private bool Whole(ShapeGroupObject group) =>
        group.Children.All(child => child.Content is ShapeGroupObject nested ? Whole(nested) : Leaf(child.Content) is not null);

    private void Members(OpenXmlCompositeElement group, ShapeGroupObject shapes, long width, long height, IReadOnlyDictionary<string, BlockContainer> stories, DocxWriteContext context, DocxBlockSink blocks)
    {
        foreach (var child in shapes.Children)
        {
            var (x, y, w, h) = child.Scaled(width, height);
            if (child.Content is ShapeGroupObject nested)
            {
                if (!Writable(nested)) continue;
                var inner = new A.TransformGroup(
                    new A.Offset { X = (long)x, Y = (long)y }, new A.Extents { Cx = (long)w, Cy = (long)h },
                    new A.ChildOffset { X = 0, Y = 0 }, new A.ChildExtents { Cx = (long)w, Cy = (long)h });
                var rotation = nested.RotationDegrees + child.RotationDegrees;
                if (rotation != 0) inner.Rotation = (int)Math.Round(rotation * 60000);
                var shape = new WPG.GroupShape(new WPG.NonVisualGroupDrawingShapeProperties(), new WPG.GroupShapeProperties(inner));
                Members(shape, nested, (long)w, (long)h, stories, context, blocks);
                group.Append(shape);
                continue;
            }

            if (Leaf(child.Content) is not { } codec) continue;
            var synthetic = new AnchoredObject(child.Content.Id, new AsCharacterAnchor(string.Empty), groupStories.Child(child.Content, stories),
                new DocumentSize(new Twip((int)(w / PulseOffice.Foundation.Units.Emu.PerTwip)), new Twip((int)(h / PulseOffice.Foundation.Units.Emu.PerTwip)))) { RotationDegrees = child.RotationDegrees };
            var element = codec.Write(synthetic, context, blocks);
            if (codec is DocxChartCodec)
                element = new WPG.GraphicFrame(
                    new WPG.NonVisualDrawingProperties { Id = 0U, Name = child.Content.Id },
                    new WPG.NonVisualGraphicFrameProperties(),
                    new WPG.Transform2D(new A.Offset { X = (long)x, Y = (long)y }, new A.Extents { Cx = (long)w, Cy = (long)h }),
                    new A.Graphic(new A.GraphicData(element) { Uri = codec.Uri }));
            else if (element.Descendants<A.Transform2D>().FirstOrDefault() is { } childTransform)
            {
                childTransform.Offset = new A.Offset { X = (long)x, Y = (long)y };
                childTransform.Extents = new A.Extents { Cx = (long)w, Cy = (long)h };
            }

            if (child.Hyperlink is { Length: > 0 } link) memberLinks.Write(element, context.Link(link));
            group.Append(element);
        }
    }

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        var width = item.Size.Width.Value * PulseOffice.Foundation.Units.Emu.PerTwip;
        var height = item.Size.Height.Value * PulseOffice.Foundation.Units.Emu.PerTwip;
        var transform = new A.TransformGroup(
            new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = width, Cy = height },
            new A.ChildOffset { X = 0, Y = 0 }, new A.ChildExtents { Cx = width, Cy = height });
        var group = new WPG.WordprocessingGroup(new WPG.NonVisualGroupDrawingShapeProperties(), new WPG.GroupShapeProperties(transform));
        switch (((EmbeddedContent)item.Content).Value)
        {
            case VectorGraphicObject vector:
                if (vector.RotationDegrees != 0) transform.Rotation = (int)Math.Round(vector.RotationDegrees * 60000);
                if (vector.FlipHorizontal) transform.HorizontalFlip = true;
                if (vector.FlipVertical) transform.VerticalFlip = true;
                var index = 0;
                foreach (var path in paths.Paths(vector))
                {
                    var properties = new WPS.ShapeProperties(
                        new A.Transform2D(new A.Offset { X = 0, Y = 0 }, new A.Extents { Cx = width, Cy = height }),
                        paths.Geometry(path.Outline));
                    properties.Append(paths.Paint(path.Paint, width, height));
                    var shape = Shape(VectorPrefix + index++.ToString(CultureInfo.InvariantCulture), properties);
                    shape.Append(new WPS.TextBodyProperties());
                    group.Append(shape);
                }

                break;
            case ShapeGroupObject shapes:
                if (shapes.RotationDegrees != 0) transform.Rotation = (int)Math.Round(shapes.RotationDegrees * 60000);
                Members(group, shapes, width, height, ((EmbeddedContent)item.Content).MemberStories, context, blocks);
                break;
        }

        return group;
    }

    public override bool Reads(OpenXmlElement root) => root is WPG.WordprocessingGroup or WPG.GroupShape;

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id)
    {
        if (root is not (WPG.WordprocessingGroup or WPG.GroupShape)) return null;
        var group = root;
        var transform = group.GetFirstChild<WPG.GroupShapeProperties>()?.TransformGroup;
        var children = group.ChildElements.Where(child => child is WPS.WordprocessingShape or PIC.Picture or WPG.WordprocessingGroup or WPG.GroupShape or WPG.GraphicFrame).ToList();
        if (children.Count > 0 && children.All(child => child is WPS.WordprocessingShape && NameOf(child)?.StartsWith(VectorPrefix, StringComparison.Ordinal) == true))
        {
            var vectorPaths = children.Select(child => child.GetFirstChild<WPS.ShapeProperties>()).OfType<WPS.ShapeProperties>()
                .Where(properties => properties.GetFirstChild<A.CustomGeometry>() is not null)
                .Select(properties => new VectorPath(paths.Outline(properties.GetFirstChild<A.CustomGeometry>()!), paths.PaintOf(properties)))
                .ToList();
            var vector = new VectorGraphicObject
            {
                Id = id,
                Asset = new VectorAsset { Id = id, Name = id, SourceKind = VectorSourceKind.InlineSvg, SvgContent = paths.Svg(vectorPaths) },
                RotationDegrees = Rotation(transform),
                FlipHorizontal = transform?.HorizontalFlip?.Value ?? false,
                FlipVertical = transform?.VerticalFlip?.Value ?? false,
            };
            return new DocxGraphic(new EmbeddedContent(vector), null, null, 0);
        }

        var offsetX = transform?.ChildOffset?.X?.Value ?? 0;
        var offsetY = transform?.ChildOffset?.Y?.Value ?? 0;
        var extentX = Math.Max(1, transform?.ChildExtents?.Cx?.Value ?? transform?.Extents?.Cx?.Value ?? 1);
        var extentY = Math.Max(1, transform?.ChildExtents?.Cy?.Value ?? transform?.Extents?.Cy?.Value ?? 1);
        var members = new List<GroupChild>();
        var stories = new Dictionary<string, BlockContainer>(StringComparer.Ordinal);
        foreach (var child in children)
        {
            var childId = context.Document.NextId("obj");
            var source = child is WPG.GraphicFrame frame ? frame.Graphic?.GraphicData?.FirstChild : child;
            var codec = child is WPG.WordprocessingGroup or WPG.GroupShape ? this : source is null ? null : leaves.FirstOrDefault(candidate => candidate.Reads(source));
            var found = source is null ? null : codec?.ReadMember(source, context, blocks, childId);
            if (found is { Content: TextBoxContent textBox }) found = found with { Content = groupStories.Member(childId, textBox) };
            if (found is not { Content: EmbeddedContent embedded } read)
            {
                context.Losses.Add("DOCX102");
                continue;
            }
            groupStories.Collect(embedded, stories);

            var nested = child is WPG.WordprocessingGroup or WPG.GroupShape;
            var box = nested ? null : child.Descendants<A.Transform2D>().FirstOrDefault();
            var frameBox = (child as WPG.GraphicFrame)?.Transform2D;
            var innerTransform = nested ? child.GetFirstChild<WPG.GroupShapeProperties>()?.TransformGroup : null;
            var x = box?.Offset?.X?.Value ?? frameBox?.Offset?.X?.Value ?? innerTransform?.Offset?.X?.Value ?? 0;
            var y = box?.Offset?.Y?.Value ?? frameBox?.Offset?.Y?.Value ?? innerTransform?.Offset?.Y?.Value ?? 0;
            var w = box?.Extents?.Cx?.Value ?? frameBox?.Extents?.Cx?.Value ?? innerTransform?.Extents?.Cx?.Value ?? extentX;
            var h = box?.Extents?.Cy?.Value ?? frameBox?.Extents?.Cy?.Value ?? innerTransform?.Extents?.Cy?.Value ?? extentY;
            members.Add(new GroupChild(portable.Portable(embedded) ?? embedded.Value, (x - offsetX) / (double)extentX, (y - offsetY) / (double)extentY, w / (double)extentX, h / (double)extentY)
            {
                RotationDegrees = read.Rotation,
                Hyperlink = memberLinks.Read(child) is { } relationship ? context.Link(relationship) : null,
            });
        }

        return members.Count == 0
            ? null
            : new DocxGraphic(new EmbeddedContent(new ShapeGroupObject { Id = id, Children = members, RotationDegrees = Rotation(transform) }, null, stories), null, null, 0);
    }

    private double Rotation(A.TransformGroup? transform) => (transform?.Rotation?.Value ?? 0) / 60000.0;

    private DocxGraphicCodec? Leaf(EmbeddedObject content) =>
        leaves.FirstOrDefault(codec => codec.Writes(new EmbeddedContent(content)));
}
