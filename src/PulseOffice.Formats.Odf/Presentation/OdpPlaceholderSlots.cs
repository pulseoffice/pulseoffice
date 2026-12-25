using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf;

internal sealed class OdpPlaceholderSlots
{
    private static readonly XNamespace Pulse = "urn:pulseoffice:presentation-master";

    public IEnumerable<XAttribute> Attributes(PlaceholderSlot? slot)
    {
        if (slot is null) yield break;
        if (slot.Kind is { Length: > 0 } kind) yield return new XAttribute(Pulse + "slot-kind", kind);
        if (slot.Index is { } index) yield return new XAttribute(Pulse + "slot-index", index.ToString(CultureInfo.InvariantCulture));
        if (slot.Size is { Length: > 0 } size) yield return new XAttribute(Pulse + "slot-size", size);
        if (slot.Vertical) yield return new XAttribute(Pulse + "slot-vertical", "true");
    }

    public PlaceholderSlot? Read(XElement element, string? presentationClass)
    {
        var kind = (string?)element.Attribute(Pulse + "slot-kind") ?? KindOf(presentationClass);
        var index = uint.TryParse((string?)element.Attribute(Pulse + "slot-index"), NumberStyles.None, CultureInfo.InvariantCulture, out var value) ? value : (uint?)null;
        var size = (string?)element.Attribute(Pulse + "slot-size");
        var vertical = (string?)element.Attribute(Pulse + "slot-vertical") == "true" || presentationClass is "vertical_title" or "vertical_outline";
        return kind is null && index is null && size is null && !vertical ? null : new PlaceholderSlot(kind, index, size, vertical);
    }

    public PlaceholderSlot? Chrome(string? presentationObject) =>
        KindOf(presentationObject) is "dt" or "ftr" or "sldNum" ? new PlaceholderSlot(KindOf(presentationObject)) : null;

    public string? ClassOf(PlaceholderSlot? slot, PlaceholderRole role, bool empty) => (slot?.Kind, role) switch
    {
        (_, PlaceholderRole.Free) => null,
        ("dt", _) => "date-time",
        ("ftr", _) => "footer",
        ("sldNum", _) => "page-number",
        ("hdr", _) => "header",
        ("pic", _) or (_, PlaceholderRole.Picture) when empty => "graphic",
        ("chart", _) when empty => "chart",
        ("tbl", _) when empty => "table",
        ("obj", _) when empty => "object",
        (_, PlaceholderRole.Title) => slot?.Vertical == true ? "vertical_title" : "title",
        (_, PlaceholderRole.Subtitle) => "subtitle",
        (_, PlaceholderRole.Body) => slot?.Vertical == true ? "vertical_outline" : "outline",
        _ => "text",
    };

    public bool IsEmptyObjectClass(string? presentationClass) => presentationClass is "graphic" or "chart" or "table" or "object";

    private string? KindOf(string? presentationClass) => presentationClass switch
    {
        "graphic" => "pic",
        "chart" => "chart",
        "table" => "tbl",
        "object" => "obj",
        "date-time" => "dt",
        "footer" => "ftr",
        "page-number" => "sldNum",
        "header" => "hdr",
        _ => null,
    };
}
