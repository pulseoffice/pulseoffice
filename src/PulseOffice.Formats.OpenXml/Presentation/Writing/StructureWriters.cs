using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Formats.OpenXml.DrawingML;
using PulseOffice.Presentations;
using PulseOffice.Text.Rich;
using D = DocumentFormat.OpenXml.Drawing;
using P = DocumentFormat.OpenXml.Presentation;

namespace PulseOffice.Formats.OpenXml;

internal sealed class PptxThemeWriter(OoxmlWriteUnits units, ColorMapCodec maps, OoxmlFormatScheme formatScheme, OoxmlThemeEffects effects)
{
    public ThemePart Write(OpenXmlPartContainer container, Theme theme)
    {
        var part = container.AddNewPart<ThemePart>();
        var colors = maps.Physical(theme.Colors, maps.For(theme.Colors));

        part.Theme = new D.Theme(
            new D.ThemeElements(
                new D.ColorScheme(
                    new D.Dark1Color(Rgb(colors.Text)),
                    new D.Light1Color(Rgb(colors.Background)),
                    new D.Dark2Color(Rgb(colors.Text2)),
                    new D.Light2Color(Rgb(colors.Background2)),
                    new D.Accent1Color(Rgb(colors.Accent1)),
                    new D.Accent2Color(Rgb(colors.Accent2)),
                    new D.Accent3Color(Rgb(colors.Accent3)),
                    new D.Accent4Color(Rgb(colors.Accent4)),
                    new D.Accent5Color(Rgb(colors.Accent5)),
                    new D.Accent6Color(Rgb(colors.Accent6)),
                    new D.Hyperlink(Rgb(colors.Hyperlink)),
                    new D.FollowedHyperlinkColor(Rgb(colors.FollowedHyperlink)))
                { Name = "Office" },
                new D.FontScheme(
                    new D.MajorFont(new D.LatinFont { Typeface = theme.Fonts.Major }),
                    new D.MinorFont(new D.LatinFont { Typeface = theme.Fonts.Minor }))
                { Name = theme.Name },
                formatScheme.Build(theme.Effects.Styles.Select(effects.Write).ToList())),
            new D.ObjectDefaults())
        { Name = theme.Name };

        part.Theme.AddNamespaceDeclaration("a", "http://schemas.openxmlformats.org/drawingml/2006/main");
        return part;
    }

    private D.RgbColorModelHex Rgb(uint argb) => new() { Val = units.Hex(argb) };

}

internal sealed class PptxMasterWriter(
    OoxmlWriteUnits units, ShapeTreeFactory trees, SeedListStyleBuilder seeds, ISlideLayoutRegistry layouts,
    BodyPropertiesBuilder bodies, ColorMapCodec maps, PptxDeckShapeMapper shapes, PptxMasterTextStyles textStyles, PptxChromeSlots chromeSlots)
{
    private readonly OoxmlPendingImages _pending = new();
    private readonly DrawingML.DrawingDuotone _duotones = new();
    private readonly DrawingML.DrawingImageTone _tones = new();

    private D.Blip Duotoned(D.Blip blip, PulseOffice.Drawing.Assets.RasterImageObject image)
    {
        _duotones.Write(blip, image.Duotone);
        _tones.Write(blip, image.Tone with { Transparency = 0 });
        return blip;
    }

    private uint _nextLayoutId;

    public void Reset() => _nextLayoutId = 2147483648U;

    public uint NextId() => _nextLayoutId++;

    private readonly XlsxShapeStyleMapper _fills = new();

    public SlideMasterPart Write(PresentationPart presentation, SlideMaster master, Theme theme)
    {
        var part = presentation.AddNewPart<SlideMasterPart>();
        shapes.Follow(theme);
        var tree = trees.Empty();
        uint shapeId = 2;
        if (master.Elements.Date) tree.Append(Element(shapeId++, "Date", P.PlaceholderValues.DateAndTime, 2, 0.04, D.TextAlignmentTypeValues.Left));
        if (master.Elements.Footer) tree.Append(Element(shapeId++, "Footer", P.PlaceholderValues.Footer, 3, 0.36, D.TextAlignmentTypeValues.Center));
        if (master.Elements.SlideNumber) tree.Append(Element(shapeId++, "SlideNumber", P.PlaceholderValues.SlideNumber, 4, 0.72, D.TextAlignmentTypeValues.Right));
        Decorate(tree, master.Objects, ref shapeId);
        var background = master.BackgroundImage is { } image
            ? new P.Background(new P.BackgroundProperties(
                master.BackgroundLayout.Mode is BackgroundImageMode.Tile
                    ? new D.BlipFill(Duotoned(_pending.Blip(image.Data.ToArray()), image), new D.Tile { HorizontalRatio = 100000, VerticalRatio = 100000, Alignment = D.RectangleAlignmentValues.TopLeft, Flip = D.TileFlipValues.None })
                    : new D.BlipFill(Duotoned(_pending.Blip(image.Data.ToArray()), image), new D.Stretch(new D.FillRectangle())),
                new D.EffectList()))
            : master.BackgroundFill is { } fill
                ? new P.Background(new P.BackgroundProperties(_fills.Fill(fill), new D.EffectList()))
            : master.BackgroundColor is { } explicitColor ? units.Background(explicitColor) : units.Background(master.Background);
        var common = new P.CommonSlideData(background, tree) { Name = master.Name };
        part.SlideMaster = new P.SlideMaster(
            common,
            maps.Build(maps.For(theme.Colors)),
            textStyles.Build(master));
        return part;
    }

    private void Decorate(P.ShapeTree tree, IEnumerable<SlideElement> objects, ref uint shapeId)
    {
        OpenXmlElement anchor = tree.GetFirstChild<P.GroupShapeProperties>()!;
        foreach (var element in objects.OfType<ObjectElement>().Where(shapes.IsDecoration).OrderBy(element => element.ZOrder))
            anchor = tree.InsertAfter(shapes.BuildDecoration(element, shapeId++), anchor);
    }

    private P.Shape Element(uint id, string name, P.PlaceholderValues type, uint index, double left, D.TextAlignmentTypeValues align) =>
        new(new P.NonVisualShapeProperties(
                new P.NonVisualDrawingProperties { Id = id, Name = name },
                new P.NonVisualShapeDrawingProperties(new D.ShapeLocks { NoGrouping = true }),
                new P.ApplicationNonVisualDrawingProperties(new P.PlaceholderShape { Type = type, Size = P.PlaceholderSizeValues.Quarter, Index = index })),
            new P.ShapeProperties(new D.Transform2D(
                new D.Offset { X = (long)(left * 12192000), Y = 6356350 },
                new D.Extents { Cx = 2743200, Cy = 365125 })),
            new P.TextBody(new D.BodyProperties(), textStyles.Chrome(align), new D.Paragraph()));

    public SlideLayoutPart Layout(SlideMasterPart master, SlideLayoutTemplate template)
    {
        var part = master.AddNewPart<SlideLayoutPart>();
        part.AddPart(master);
        var tree = trees.Empty();
        uint shapeId = 2;
        for (var index = 0; index < template.Placeholders.Count; index++)
        {
            var placeholder = template.Placeholders[index];
            tree.Append(trees.Placeholder(shapeId++, placeholder.Role, template.SlotAt(index),
                units.Transform(placeholder.Bounds),
                new P.TextBody(bodies.Build(placeholder.Frame), seeds.Build(placeholder.Seed), new D.Paragraph())));
        }
        if (!template.Placeholders.Any(placeholder => placeholder.IsChrome))
            foreach (var chrome in ChromeSlots(master))
                tree.Append(InheritedChrome(shapeId++, chrome));
        Decorate(tree, template.Objects, ref shapeId);

        var common = template.Background is { } background
            ? new P.CommonSlideData(units.Background(background), tree)
            : new P.CommonSlideData(tree);
        common.Name = template.HasOwnName ? template.Name : StandardLayoutNames.Of(template.Kind);

        part.SlideLayout = new P.SlideLayout(common)
        {
            Type = new EnumValue<P.SlideLayoutValues>(new P.SlideLayoutValues(layouts.OoxmlType(template.Kind))),
        };
        if (template.HideMasterObjects) part.SlideLayout.ShowMasterShapes = false;

        var ids = master.SlideMaster!.GetFirstChild<P.SlideLayoutIdList>();
        if (ids is null)
        {
            ids = new P.SlideLayoutIdList();
            master.SlideMaster.InsertAfter(ids, master.SlideMaster.GetFirstChild<P.ColorMap>());
        }
        ids.Append(new P.SlideLayoutId { Id = _nextLayoutId++, RelationshipId = master.GetIdOfPart(part) });

        return part;
    }

    private P.Shape InheritedChrome(uint id, PlaceholderSlot slot) =>
        new(new P.NonVisualShapeProperties(
                new P.NonVisualDrawingProperties { Id = id, Name = chromeSlots.Name(slot) },
                new P.NonVisualShapeDrawingProperties(new D.ShapeLocks { NoGrouping = true }),
                new P.ApplicationNonVisualDrawingProperties(trees.Slot(slot))),
            new P.ShapeProperties(),
            new P.TextBody(new D.BodyProperties(), new D.ListStyle(), new D.Paragraph()));

    private IEnumerable<PlaceholderSlot> ChromeSlots(SlideMasterPart master)
    {
        var types = (master.SlideMaster?.CommonSlideData?.ShapeTree?.Elements<P.Shape>() ?? [])
            .Select(shape => shape.NonVisualShapeProperties?.ApplicationNonVisualDrawingProperties?.GetFirstChild<P.PlaceholderShape>()?.Type?.Value)
            .ToList();
        if (types.Contains(P.PlaceholderValues.DateAndTime)) yield return chromeSlots.Date;
        if (types.Contains(P.PlaceholderValues.Footer)) yield return chromeSlots.Footer;
        if (types.Contains(P.PlaceholderValues.SlideNumber)) yield return chromeSlots.Number;
    }
}

internal interface IPptxObjectWriter
{
    bool CanWrite(PulseOffice.Document.Embedding.EmbeddedObject content);

    OpenXmlElement? Write(ObjectElement element, uint shapeId, SlidePart slide);
}

internal abstract class PptxObjectWriter<TContent>(OoxmlAltTextMapper altText) : IPptxObjectWriter
    where TContent : PulseOffice.Document.Embedding.EmbeddedObject
{
    public virtual bool CanWrite(PulseOffice.Document.Embedding.EmbeddedObject content) => content is TContent;

    private readonly OoxmlObjectNameMapper _names = new();

    public OpenXmlElement? Write(ObjectElement element, uint shapeId, SlidePart slide) =>
        Build(element, (TContent)element.Content, shapeId, slide) is { } written ? _names.Write(altText.Write(written, element.Content), element.Content) : null;

    protected abstract OpenXmlElement? Build(ObjectElement element, TContent content, uint shapeId, SlidePart slide);
}

internal sealed class ChartWriter(PptxDeckChartMapper charts, OoxmlAltTextMapper altText)
    : PptxObjectWriter<PulseOffice.Charts.ChartDefinition>(altText)
{
    protected override OpenXmlElement? Build(ObjectElement element, PulseOffice.Charts.ChartDefinition chart, uint shapeId, SlidePart slide) =>
        charts.Build(element, chart, shapeId, slide);
}

internal sealed class TableWriter(PptxDeckTableMapper tables, PptxGridTableStyles grids, OoxmlAltTextMapper altText)
    : PptxObjectWriter<PulseOffice.Document.Embedding.DataTableObject>(altText)
{
    protected override OpenXmlElement? Build(ObjectElement element, PulseOffice.Document.Embedding.DataTableObject table, uint shapeId, SlidePart slide) =>
        tables.Build(element, table, shapeId, table.Style.Grid && !table.Style.OwnLook ? grids.Ensure(slide, table.Style) : null);
}

internal sealed class PackageWriter(PptxDeckShapeMapper shapes, OoxmlAltTextMapper altText)
    : PptxObjectWriter<PulseOffice.Document.Embedding.PackagedObject>(altText)
{
    protected override OpenXmlElement? Build(ObjectElement element, PulseOffice.Document.Embedding.PackagedObject packaged, uint shapeId, SlidePart slide) =>
        shapes.BuildOle(element, packaged, shapeId, slide);
}

internal sealed class DrawingWriter(PptxDeckShapeMapper shapes, OoxmlAltTextMapper altText)
    : PptxObjectWriter<PulseOffice.Document.Embedding.EmbeddedObject>(altText)
{
    protected override OpenXmlElement? Build(ObjectElement element, PulseOffice.Document.Embedding.EmbeddedObject content, uint shapeId, SlidePart slide) =>
        shapes.Build(element, shapeId, slide);
}
