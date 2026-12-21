using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Document.Slicers;
using PulseOffice.Foundation.Units;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using Namespaces = PulseOffice.Formats.Packaging.OdfPackage.Namespaces;

namespace PulseOffice.Formats.Odf;

internal sealed class OdsSlicers
{
    private readonly XNamespace _pulse = "urn:pulseoffice:pivot";
    private readonly AnchoredFrames _frames = new();
    private readonly OdfDrawUnits _units = new();
    private readonly OdfDrawRotation _rotation = new();

    public IReadOnlyDictionary<CellAddress, List<XElement>> BuildFrames(Worksheet sheet)
    {
        ArgumentNullException.ThrowIfNull(sheet);
        var frames = new Dictionary<CellAddress, List<XElement>>();
        foreach (var placed in sheet.Objects)
        {
            if (placed.Content is not DataFilterObject content) continue;
            if (!frames.TryGetValue(placed.Anchor, out var list)) frames[placed.Anchor] = list = [];
            var frame = new XElement(Namespaces.Draw + "frame",
                new XAttribute(XNamespace.Xmlns + "pulsepivot", _pulse.NamespaceName),
                new XAttribute(Namespaces.Draw + "name", placed.Id),
                new XAttribute(Namespaces.Draw + "z-index", placed.ZOrder.ToString(CultureInfo.InvariantCulture)),
                new XAttribute(Namespaces.Svg + "width", _units.Length(placed.Size.Width)),
                new XAttribute(Namespaces.Svg + "height", _units.Length(placed.Size.Height)),
                new XElement(Namespaces.Draw + "text-box", SlicerFallbackText.Lines(content).Select(line => new XElement(Namespaces.Text + "p", line))),
                Element(content));
            _rotation.Place(frame, placed.OffsetX, placed.OffsetY, placed.Size.Width, placed.Size.Height, 0);
            list.Add(frame);
        }
        return frames;
    }

    private XElement Element(DataFilterObject content)
    {
        var element = new XElement(_pulse + (content is TimelineObject ? "timeline" : "slicer"),
            Attribute("field", content.Target.FieldName),
            Attribute("level", content.Target.Level),
            content.Target.TableName is { } table ? Attribute("table", table) : null,
            Attribute("name", content.Name ?? string.Empty),
            Attribute("caption", content.Caption),
            Attribute("show-caption", content.ShowCaption),
            Attribute("style", content.StyleName),
            content.Target.PivotIds.Select(id => new XElement(_pulse + "pivot", Attribute("id", id))),
            content.ForeignSettings is { Length: > 0 } foreign ? new XElement(_pulse + "foreign", foreign) : null);
        switch (content)
        {
            case SlicerObject slicer:
                element.Add(
                    Attribute("columns", slicer.Columns),
                    Attribute("button-height", _units.Length(slicer.ButtonHeight)),
                    Attribute("descending", slicer.SortDescending),
                    Attribute("dim-empty", slicer.DimItemsWithoutData),
                    Attribute("empty-last", slicer.ItemsWithoutDataLast),
                    Attribute("hide-empty", slicer.HideItemsWithoutData),
                    Attribute("multi-select", slicer.MultiSelect),
                    Attribute("first-line", slicer.FirstLine));
                break;
            case TimelineObject timeline:
                element.Add(
                    Attribute("dates", timeline.Level.ToString()),
                    Attribute("show-selection", timeline.ShowSelection),
                    Attribute("show-levels", timeline.ShowLevels),
                    Attribute("show-scrollbar", timeline.ShowScrollbar),
                    timeline.Scroll is { } scroll ? Attribute("scroll", scroll.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)) : null);
                break;
        }
        return element;
    }

    public IReadOnlyList<PlacedObject> Read(XElement table)
    {
        ArgumentNullException.ThrowIfNull(table);
        var placed = new List<PlacedObject>();
        foreach (var (frame, anchor) in _frames.In(table).ToList())
        {
            if ((frame.Element(_pulse + "slicer") ?? frame.Element(_pulse + "timeline")) is not { } element) continue;
            var size = new DocumentSize(
                _units.Parse((string?)frame.Attribute(Namespaces.Svg + "width"), 1),
                _units.Parse((string?)frame.Attribute(Namespaces.Svg + "height"), 1));
            var position = _rotation.Read(frame, size.Width, size.Height);
            var id = (string?)frame.Attribute(Namespaces.Draw + "name") ?? $"slicer{placed.Count + 1}";
            frame.Element(Namespaces.Draw + "text-box")?.Remove();
            placed.Add(new PlacedObject
            {
                Id = id,
                Content = Content(element, id, size),
                Anchor = anchor,
                OffsetX = position.X,
                OffsetY = position.Y,
                Size = size,
                ZOrder = _units.Order(frame) is var order and >= 0 ? order : placed.Count,
            });
        }
        return placed;
    }

    private DataFilterObject Content(XElement element, string id, DocumentSize size)
    {
        var target = new SlicerTarget
        {
            FieldName = Text(element, "field") ?? string.Empty,
            Level = Text(element, "level") ?? string.Empty,
            TableName = Text(element, "table"),
            PivotIds = [.. element.Elements(_pulse + "pivot").Select(pivot => Text(pivot, "id")).OfType<string>()],
        };
        DataFilterObject content = element.Name.LocalName == "timeline"
            ? new TimelineObject
            {
                Id = id,
                Target = target,
                StyleName = Text(element, "style") ?? TimelineObject.DefaultStyle,
                Level = Enum.TryParse<TimelineLevel>(Text(element, "dates"), out var level) ? level : TimelineLevel.Months,
                ShowSelection = Flag(element, "show-selection", true),
                ShowLevels = Flag(element, "show-levels", true),
                ShowScrollbar = Flag(element, "show-scrollbar", true),
                Scroll = DateOnly.TryParseExact(Text(element, "scroll"), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var scroll) ? scroll : null,
            }
            : new SlicerObject
            {
                Id = id,
                Target = target,
                StyleName = Text(element, "style") ?? SlicerObject.DefaultStyle,
                Columns = Math.Max(1, Number(element, "columns") ?? 1),
                ButtonHeight = _units.Parse(Text(element, "button-height"), 1) is { Value: > 0 } height ? height : SlicerObject.StandardButtonHeight,
                SortDescending = Flag(element, "descending", false),
                DimItemsWithoutData = Flag(element, "dim-empty", true),
                ItemsWithoutDataLast = Flag(element, "empty-last", true),
                HideItemsWithoutData = Flag(element, "hide-empty", false),
                MultiSelect = Flag(element, "multi-select", false),
                FirstLine = Math.Max(0, Number(element, "first-line") ?? 0),
            };
        return content with
        {
            Name = Text(element, "name") is { Length: > 0 } name ? name : null,
            NaturalSize = size,
            Caption = Text(element, "caption") ?? string.Empty,
            ShowCaption = Flag(element, "show-caption", true),
            ForeignSettings = element.Element(_pulse + "foreign")?.Value,
        };
    }

    private XAttribute Attribute(string name, object value) => new(_pulse + name, value);

    private string? Text(XElement element, string name) => (string?)element.Attribute(_pulse + name);

    private int? Number(XElement element, string name) =>
        int.TryParse(Text(element, name), NumberStyles.Integer, CultureInfo.InvariantCulture, out var number) ? number : null;

    private bool Flag(XElement element, string name, bool standard) => Text(element, name) switch
    {
        "true" => true,
        "false" => false,
        _ => standard,
    };
}
