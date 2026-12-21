using System.Xml.Linq;
using DocumentFormat.OpenXml;
using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Xdr = DocumentFormat.OpenXml.Drawing.Spreadsheet;

namespace PulseOffice.Formats.OpenXml;

internal sealed record XlsxDrawnSlicer(string Name, bool IsTimeline, PlacedObject Seed);

internal sealed class XlsxSlicerDrawing
{
    private readonly XNamespace _mc = "http://schemas.openxmlformats.org/markup-compatibility/2006";
    private readonly XNamespace _xdr = "http://schemas.openxmlformats.org/drawingml/2006/spreadsheetDrawing";
    private readonly XNamespace _a = "http://schemas.openxmlformats.org/drawingml/2006/main";
    private readonly XNamespace _pivotSlicer = "http://schemas.microsoft.com/office/drawing/2010/slicer";
    private readonly XNamespace _tableSlicer = "http://schemas.microsoft.com/office/drawing/2012/slicer";
    private readonly XNamespace _timeline = "http://schemas.microsoft.com/office/drawing/2012/timeslicer";
    private readonly XNamespace _main2010 = "http://schemas.microsoft.com/office/drawing/2010/main";
    private readonly XlsxCellAnchors _anchors = new();
    private readonly OoxmlAltTextMapper _altText = new();
    private const uint FirstIdentifier = 5000;

    public IEnumerable<OpenXmlCompositeElement> BuildAnchors(Worksheet sheet, Workbook workbook)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        ArgumentNullException.ThrowIfNull(workbook);
        if (!sheet.Objects.Any(placed => placed.Content is DataFilterObject)) yield break;

        var identifier = FirstIdentifier;
        foreach (var slicer in new XlsxSlicerNames(workbook).Slicers.Where(slicer => ReferenceEquals(slicer.Sheet, sheet)))
        {
            var content = new AlternateContent(Content(slicer, ++identifier).ToString(SaveOptions.DisableFormatting));
            yield return _anchors.Create(sheet.Layout, slicer.Placed, content, new Xdr.ClientData());
        }
    }

    private XElement Content(XlsxNamedSlicer slicer, uint identifier)
    {
        var (prefix, requires, data) = slicer.Content is TimelineObject ? ("tsle", _timeline, new XElement(_timeline + "timeslicer", new XAttribute("name", slicer.Name)))
            : slicer.Content.Target.TableName is not null ? ("sle15", _tableSlicer, new XElement(_pivotSlicer + "slicer", new XAttribute(XNamespace.Xmlns + "sle", _pivotSlicer), new XAttribute("name", slicer.Name)))
            : ("a14", _main2010, new XElement(_pivotSlicer + "slicer", new XAttribute(XNamespace.Xmlns + "sle", _pivotSlicer), new XAttribute("name", slicer.Name)));
        var size = slicer.Placed.Size;
        var identity = new XElement(_xdr + "cNvPr", new XAttribute("id", identifier), new XAttribute("name", slicer.Placed.Id));
        return new XElement(_mc + "AlternateContent",
            new XAttribute(XNamespace.Xmlns + "mc", _mc),
            new XAttribute(XNamespace.Xmlns + "xdr", _xdr),
            new XAttribute(XNamespace.Xmlns + "a", _a),
            new XElement(_mc + "Choice",
                new XAttribute(XNamespace.Xmlns + prefix, requires),
                new XAttribute("Requires", prefix),
                new XElement(_xdr + "graphicFrame", new XAttribute("macro", string.Empty),
                    new XElement(_xdr + "nvGraphicFramePr", identity, new XElement(_xdr + "cNvGraphicFramePr")),
                    new XElement(_xdr + "xfrm", Point("off", "x", "y", 0, 0), Point("ext", "cx", "cy", 0, 0)),
                    new XElement(_a + "graphic", new XElement(_a + "graphicData",
                        new XAttribute("uri", slicer.Content is TimelineObject ? _timeline.NamespaceName : _pivotSlicer.NamespaceName), data)))),
            new XElement(_mc + "Fallback",
                new XElement(_xdr + "sp", new XAttribute("macro", string.Empty), new XAttribute("textlink", string.Empty),
                    new XElement(_xdr + "nvSpPr", new XElement(_xdr + "cNvPr", new XAttribute("id", 0), new XAttribute("name", string.Empty)), new XElement(_xdr + "cNvSpPr")),
                    new XElement(_xdr + "spPr",
                        new XElement(_a + "xfrm", Point("off", "x", "y", 0, 0), Point("ext", "cx", "cy", Emu.FromTwips(size.Width).Value, Emu.FromTwips(size.Height).Value)),
                        new XElement(_a + "prstGeom", new XAttribute("prst", "rect"), new XElement(_a + "avLst")),
                        Fill("FFFFFF"),
                        new XElement(_a + "ln", new XAttribute("w", 9525), Fill("999999"))),
                    new XElement(_xdr + "txBody",
                        new XElement(_a + "bodyPr", new XAttribute("vertOverflow", "clip"), new XAttribute("horzOverflow", "clip")),
                        new XElement(_a + "lstStyle"),
                        SlicerFallbackText.Lines(slicer.Content).Select((line, at) => new XElement(_a + "p", new XElement(_a + "r",
                            new XElement(_a + "rPr", new XAttribute("sz", 1100), at == 0 ? new XAttribute("b", 1) : null, Fill("000000")),
                            new XElement(_a + "t", line))))))));
    }

    private XElement Fill(string color) => new(_a + "solidFill", new XElement(_a + "srgbClr", new XAttribute("val", color)));

    private XElement Point(string name, string first, string second, long x, long y) =>
        new(_a + name, new XAttribute(first, x), new XAttribute(second, y));

    public IReadOnlyList<XlsxDrawnSlicer> Read(DrawingsPart? part, SheetLayout layout)
    {
        ArgumentNullException.ThrowIfNull(layout);
        if (part?.WorksheetDrawing is not { } drawing) return [];
        var anchors = new XlsxAnchorLayout(layout);
        var described = _altText.ReadByName(drawing);
        var drawn = new List<XlsxDrawnSlicer>();
        foreach (var anchor in drawing.ChildElements.OfType<OpenXmlCompositeElement>())
        {
            var found = anchor.Descendants().FirstOrDefault(element =>
                element.LocalName == "slicer" && element.NamespaceUri == _pivotSlicer.NamespaceName
                || element.LocalName == "timeslicer" && element.NamespaceUri == _timeline.NamespaceName);
            if (found is null) continue;
            var name = found.GetAttributes().Where(attribute => attribute.LocalName == "name").Select(attribute => attribute.Value).FirstOrDefault();
            if (name is not { Length: > 0 }) continue;
            var seed = new PlacedObject { Id = name, Anchor = new CellAddress(0, 0), Content = new SlicerObject { Id = name, Name = name, StyleName = SlicerObject.DefaultStyle, Target = new SlicerTarget { FieldName = string.Empty } } };
            var identity = anchor.Descendants().FirstOrDefault(element => element.LocalName == "cNvPr")?.GetAttributes().Where(attribute => attribute.LocalName == "name").Select(attribute => attribute.Value).FirstOrDefault();
            if (identity is { Length: > 0 } && described.TryGetValue(identity, out var text)) seed = seed with { Content = text.ApplyTo(seed.Content) };
            drawn.Add(new XlsxDrawnSlicer(name, found.LocalName == "timeslicer", anchors.Place(anchor, seed, SlicerObject.StandardSize)));
        }
        return drawn;
    }
}
