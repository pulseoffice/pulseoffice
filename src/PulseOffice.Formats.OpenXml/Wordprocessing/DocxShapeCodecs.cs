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



public sealed class DocxShapeCodec(XlsxShapeStyleMapper styles, IShapePresets presets, IFrameChains chains, DocxTextBoxLook looks, PulseOffice.Documents.Styles.IStyleResolver resolver) : DocxGraphicCodec
{
    private readonly DrawingPresetGeometry _presetGeometry = new(presets);
    private readonly DrawingDimensionLines _dimensions = new();

    public override string Uri => "http://schemas.microsoft.com/office/word/2010/wordprocessingShape";

    public override bool Writes(AnchoredContent content) => content is TextBoxContent or EmbeddedContent { Value: ShapeObject };

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        var transform = Transform(item);
        switch (item.Content)
        {
            case TextBoxContent box:
            {
                var shape = new WPS.WordprocessingShape(new WPS.NonVisualDrawingShapeProperties { TextBox = true });
                var boxProperties = new WPS.ShapeProperties(transform,
                    new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle });
                var look = resolver.ResolveFrame(context.Document.Styles, item);
                boxProperties.Append(looks.Write(look));
                shape.Append(boxProperties);
                var chain = chains.Chained(context.Document, item) ? chains.Chain(context.Document, item) : [];
                var position = chain.Select((member, index) => (member, index)).FirstOrDefault(pair => ReferenceEquals(pair.member, item)).index;
                var link = chain.Count == 0 ? (ushort)0 : (ushort)context.Drawings[chain[0].Id];
                if (chain.Count > 0 && position > 0) shape.Append(new WPS.LinkedTextBox { Id = link, Sequence = (ushort)position });
                else shape.Append(new WPS.TextBoxInfo2(new W.TextBoxContent(blocks(box.Content))) { Id = chain.Count > 0 ? link : null });
                var padding = (int)Math.Round((look.Padding ?? 0) * 12700);
                var body = new WPS.TextBodyProperties { LeftInset = padding, TopInset = padding, RightInset = padding, BottomInset = padding };
                if (box.AutoGrowHeight) body.Append(new A.ShapeAutoFit());
                else body.Append(new A.NoAutoFit());
                shape.Append(body);
                return shape;
            }

            default:
            {
                var original = (ShapeObject)((EmbeddedContent)item.Content).Value;
                var value = _dimensions.Fallback(original, new DocumentSize(new Emu(transform.Extents?.Cx?.Value ?? 0).ToTwips(), new Emu(transform.Extents?.Cy?.Value ?? 0).ToTwips()));
                if (value.FlipHorizontal) transform.HorizontalFlip = true;
                if (value.FlipVertical) transform.VerticalFlip = true;
                if (value.RotationDegrees != 0 && item.RotationDegrees == 0) transform.Rotation = (int)Math.Round(value.RotationDegrees * 60000);
                var properties = new WPS.ShapeProperties(transform,
                    original.Dimension is { } dimension ? _dimensions.Geometry(value, dimension, original.Style.Line) : _presetGeometry.Build(value));
                properties.Append(value.Shape is ShapeKind.Line && value.Dimension is null ? new A.NoFill() : styles.Fill(value.Style.Fill));
                properties.Append(styles.Line(value.Style.Line));
                if (styles.Effects(value.Style) is { } effects) properties.Append(effects);
                _dimensions.Write(properties, original);
                var shape = new WPS.WordprocessingShape(new WPS.NonVisualDrawingShapeProperties(), properties);
                if (item.Content.Story is { } story && !Blank(story, context.Document.Objects))
                    shape.Append(new WPS.TextBoxInfo2(new W.TextBoxContent(blocks(story))));
                else if (!string.IsNullOrEmpty(value.Text))
                    shape.Append(new WPS.TextBoxInfo2(new W.TextBoxContent(new W.Paragraph(new W.Run(new W.Text(value.Text) { Space = SpaceProcessingModeValues.Preserve })))));
                var text = styles.Body(value.Style.Text);
                var body = new WPS.TextBodyProperties(text.ChildElements.Select(child => child.CloneNode(true)));
                foreach (var attribute in text.GetAttributes()) body.SetAttribute(attribute);
                shape.Append(body);
                return shape;
            }
        }
    }

    public override bool Reads(OpenXmlElement root) => root is WPS.WordprocessingShape;

    private static bool Blank(BlockContainer story, AnchoredObjectCollection objects) =>
        story.Blocks.All(block => block is ParagraphBlock { Length: 0, Marks.Count: 0 } && !objects.AnchoredTo(block.Id).Any());

    private bool Visible(WPS.ShapeProperties? properties) =>
        properties?.GetFirstChild<A.SolidFill>() is { } fill && fill.RgbColorModelHex?.Val?.Value?.Equals("FFFFFF", StringComparison.OrdinalIgnoreCase) != true
        || properties?.GetFirstChild<A.GradientFill>() is not null || properties?.GetFirstChild<A.BlipFill>() is not null
        || properties?.GetFirstChild<A.Outline>() is { } line && line.GetFirstChild<A.NoFill>() is null && line.HasChildren;

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id) => Read(root, context, blocks, id, member: false);

    public override DocxGraphic? ReadMember(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id) => Read(root, context, blocks, id, member: true);

    private DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id, bool member)
    {
        if (root is not WPS.WordprocessingShape shape) return null;
        var properties = shape.GetFirstChild<WPS.ShapeProperties>();
        var content = shape.GetFirstChild<WPS.TextBoxInfo2>()?.TextBoxContent;
        var geometry = properties?.GetFirstChild<A.PresetGeometry>()?.Preset?.InnerText;
        var linked = shape.GetFirstChild<WPS.LinkedTextBox>();
        if (_dimensions.Carries(properties))
            return new DocxGraphic(new EmbeddedContent(_dimensions.Restore(new ShapeObject
            {
                Id = id,
                Shape = ShapeKind.Line,
                Style = Bodied(styles.Read(properties!, null), shape.GetFirstChild<WPS.TextBodyProperties>()),
                FlipHorizontal = properties!.Transform2D?.HorizontalFlip?.Value ?? false,
                FlipVertical = properties.Transform2D?.VerticalFlip?.Value ?? false,
            }, properties), null), null, null, Rotation(properties.Transform2D));
        var isTextBox = !member && (shape.GetFirstChild<WPS.NonVisualDrawingShapeProperties>()?.TextBox?.Value == true
                        || (geometry is null or "rect" && content is not null && properties?.GetFirstChild<A.NoFill>() is not null));
        var holdsTables = content?.Descendants<W.Table>().Any() == true;
        if (holdsTables && !isTextBox && linked is null && geometry is not (null or "rect")) context.Losses.Add("DOCX124");
        isTextBox |= holdsTables;
        var turnedBox = false;
        var bodyProperties = shape.GetFirstChild<WPS.TextBodyProperties>();
        if ((isTextBox || linked is not null) && styles.BodyLayout(bodyProperties, ShapeTextStyle.Default).Layout.Flow != PulseOffice.Text.Rich.TextFlow.Horizontal)
        {
            if (holdsTables || linked is not null || shape.GetFirstChild<WPS.TextBoxInfo2>()?.Id?.Value is not null) context.Losses.Add("DOCX290");
            else (isTextBox, turnedBox) = (false, true);
        }
        var transform = properties?.Transform2D;
        if (isTextBox || linked is not null)
        {
            var box = new TextBoxContent(new BlockContainer(content is null ? [] : blocks(content.ChildElements)))
            {
                AutoGrowHeight = shape.GetFirstChild<WPS.TextBodyProperties>()?.GetFirstChild<A.ShapeAutoFit>() is not null,
                Look = Padded(Visible(properties) ? looks.Read(properties) : null, shape.GetFirstChild<WPS.TextBodyProperties>()),
            };
            if (looks.Approximated(properties)) context.Losses.Add("DOCX184");
            if (linked is { Id.Value: var chainId }) context.TextBoxLinks.Add(new DocxTextBoxLink(chainId, linked.Sequence?.Value ?? 1, id));
            else if (shape.GetFirstChild<WPS.TextBoxInfo2>()?.Id?.Value is { } headId) context.TextBoxLinks.Add(new DocxTextBoxLink(headId, 0, id));
            return new DocxGraphic(box, null, null, Rotation(transform));
        }

        var story = content is null ? null : new BlockContainer(blocks(content.ChildElements));
        var value = _presetGeometry.Shaped(new ShapeObject
        {
            Id = id,
            Shape = ShapeKind.Rectangle,
            Style = Bodied(turnedBox ? Bare(styles.Read(properties, null), properties) : styles.Read(properties, null), bodyProperties),
            FlipHorizontal = transform?.HorizontalFlip?.Value ?? false,
            FlipVertical = transform?.VerticalFlip?.Value ?? false,
        }, geometry, properties?.GetFirstChild<A.PresetGeometry>());
        return new DocxGraphic(new EmbeddedContent(value, story is { Blocks.Count: > 0 } ? story : null), null, null, Rotation(transform));
    }

    private ShapeStyle Bare(ShapeStyle style, WPS.ShapeProperties? properties) => style with
    {
        Fill = properties?.ChildElements.Any(child => child is A.SolidFill or A.GradientFill or A.BlipFill or A.PatternFill) == true ? style.Fill : style.Fill with { Kind = ShapeFillKind.None },
        Line = properties?.GetFirstChild<A.Outline>() is null ? style.Line with { Dash = ShapeStrokeStyle.None } : style.Line,
    };

    private const int DefaultSideInset = 91440;

    private PulseOffice.Documents.Styles.FrameProperties? Padded(PulseOffice.Documents.Styles.FrameProperties? look, WPS.TextBodyProperties? body)
    {
        var padding = (body?.LeftInset?.Value ?? DefaultSideInset) / 12700.0;
        return padding <= 0 && look is null ? null : (look ?? new PulseOffice.Documents.Styles.FrameProperties()) with { Padding = padding };
    }

    private ShapeStyle Bodied(ShapeStyle style, WPS.TextBodyProperties? body) => style with
    {
        Text = styles.BodyLayout(body, style.Text) with
        {
            Vertical = body?.Anchor?.InnerText is { Length: > 0 } anchor ? styles.Anchor(anchor) : TextVerticalPlacement.Top,
            Inset = body?.LeftInset?.Value is { } inset ? new Twip((int)Math.Round(inset / (double)PulseOffice.Foundation.Units.Emu.PerTwip)) : style.Text.Inset,
        },
    };
}

public sealed class DocxFreeformCodec(XlsxShapeStyleMapper styles, OoxmlVectorPaths paths) : DocxGraphicCodec
{
    public override string Uri => "http://schemas.microsoft.com/office/word/2010/wordprocessingShape";

    public override bool Writes(AnchoredContent content) => content is EmbeddedContent { Value: FreeformObject };

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        var freeform = (FreeformObject)((EmbeddedContent)item.Content).Value;
        var transform = Transform(item);
        if (freeform.RotationDegrees != 0 && item.RotationDegrees == 0) transform.Rotation = (int)Math.Round(freeform.RotationDegrees * 60000);
        var properties = new WPS.ShapeProperties(transform, paths.Geometry(freeform.Path.ToOutline()));
        properties.Append(styles.Fill(freeform.Style.Fill));
        properties.Append(styles.Line(freeform.Style.Line));
        if (styles.Effects(freeform.Style) is { } effects) properties.Append(effects);
        var shape = Shape(null, properties);
        if (item.Content.Story is { Blocks.Count: > 0 } story && story.Blocks.Any(block => block is not ParagraphBlock { Length: 0 }))
            shape.Append(new WPS.TextBoxInfo2(new W.TextBoxContent(blocks(story))));
        shape.Append(new WPS.TextBodyProperties());
        return shape;
    }

    private readonly DrawingDimensionLines _dimensions = new();

    public override bool Reads(OpenXmlElement root) =>
        root is WPS.WordprocessingShape shape && shape.GetFirstChild<WPS.ShapeProperties>() is { } properties
        && properties.GetFirstChild<A.CustomGeometry>() is not null && !_dimensions.Carries(properties);

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id)
    {
        var properties = root.GetFirstChild<WPS.ShapeProperties>();
        if (properties?.GetFirstChild<A.CustomGeometry>() is not { } geometry) return null;
        var content = root.GetFirstChild<WPS.TextBoxInfo2>()?.TextBoxContent;
        var story = content?.Descendants<W.Text>().Any(text => !string.IsNullOrWhiteSpace(text.Text)) == true ? new BlockContainer(blocks(content.ChildElements)) : null;
        var value = new FreeformObject
        {
            Id = id,
            Path = FreeformPath.FromOutline(paths.Outline(geometry)),
            Style = styles.Read(properties, null),
            RotationDegrees = Rotation(properties.Transform2D),
        };
        return new DocxGraphic(new EmbeddedContent(value, story), NameOf(root), null, 0);
    }
}

public sealed class DocxFontworkCodec(FontworkWarps warps) : DocxGraphicCodec
{
    public override string Uri => "http://schemas.microsoft.com/office/word/2010/wordprocessingShape";

    public override bool Writes(AnchoredContent content) => content is EmbeddedContent { Value: FontworkObject };

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks)
    {
        var fontwork = (FontworkObject)((EmbeddedContent)item.Content).Value;
        var shape = new WPS.WordprocessingShape(new WPS.NonVisualDrawingShapeProperties(),
            new WPS.ShapeProperties(Transform(item), new A.PresetGeometry(new A.AdjustValueList()) { Preset = A.ShapeTypeValues.Rectangle }, new A.NoFill(), new A.Outline(new A.NoFill())));
        var run = new W.RunProperties(new W.RunFonts { Ascii = fontwork.FontFamily, HighAnsi = fontwork.FontFamily }, new W.Bold { Val = fontwork.Bold }, new W.Italic { Val = fontwork.Italic });
        if (fontwork.Style.Fill.IsVisible) run.Append(new W.Color { Val = fontwork.Style.Fill.ColorHex.TrimStart('#') });
        run.Append(new W.FontSize { Val = "72" });
        shape.Append(new WPS.TextBoxInfo2(new W.TextBoxContent(new W.Paragraph(
            new W.ParagraphProperties(new W.Justification { Val = W.JustificationValues.Center }),
            new W.Run(run, new W.Text(fontwork.Text) { Space = SpaceProcessingModeValues.Preserve })))));
        shape.Append(new WPS.TextBodyProperties(
            new A.PresetTextWarp(new A.AdjustValueList()) { Preset = new EnumValue<A.TextShapeValues>(new A.TextShapeValues(warps.Ooxml(fontwork.Warp))) },
            new A.NormalAutoFit()) { Wrap = A.TextWrappingValues.None });
        return shape;
    }

    public override bool Reads(OpenXmlElement root) =>
        root.GetFirstChild<WPS.TextBodyProperties>()?.GetFirstChild<A.PresetTextWarp>()?.Preset?.InnerText is { } preset && preset != "textNoShape";

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id)
    {
        var warp = root.GetFirstChild<WPS.TextBodyProperties>()?.GetFirstChild<A.PresetTextWarp>()?.Preset?.InnerText;
        var content = root.GetFirstChild<WPS.TextBoxInfo2>()?.TextBoxContent;
        var run = content?.Descendants<W.RunProperties>().FirstOrDefault();
        var colour = run?.GetFirstChild<W.Color>()?.Val?.Value;
        var value = new FontworkObject
        {
            Id = id,
            Text = string.Join(" ", content?.Descendants<W.Paragraph>().Select(paragraph => string.Concat(paragraph.Descendants<W.Text>().Select(text => text.Text))) ?? []),
            Warp = warps.FromOoxml(warp),
            Bold = run?.GetFirstChild<W.Bold>() is { } bold ? bold.Val?.Value ?? true : true,
            Italic = run?.GetFirstChild<W.Italic>() is { } italic && (italic.Val?.Value ?? true),
            FontFamily = run?.GetFirstChild<W.RunFonts>()?.Ascii?.Value ?? "Inter",
            Style = colour is { Length: 6 } ? ShapeStyle.Default with { Fill = ShapeStyle.Default.Fill with { ColorHex = "#" + colour } } : ShapeStyle.Default,
        };
        return new DocxGraphic(new EmbeddedContent(value), null, null, 0);
    }
}

public sealed class DocxChartCodec(InlineChartParts charts) : DocxGraphicCodec
{
    public override string Uri => "http://schemas.openxmlformats.org/drawingml/2006/chart";

    public override bool Writes(AnchoredContent content) => content is EmbeddedContent { Value: ChartDefinition };

    public override OpenXmlElement Write(AnchoredObject item, DocxWriteContext context, DocxBlockSink blocks) =>
        new C.ChartReference { Id = charts.Write(context.Part, (ChartDefinition)((EmbeddedContent)item.Content).Value) };

    public override bool Reads(OpenXmlElement root) => root is C.ChartReference;

    public override DocxGraphic? Read(OpenXmlElement root, DocxReadContext context, DocxBlockSource blocks, string id) =>
        charts.Read(context.Part, (root as C.ChartReference)?.Id?.Value, id) is { } chart
            ? new DocxGraphic(new EmbeddedContent(chart), null, null, 0)
            : null;
}
