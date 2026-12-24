using System.Globalization;
using System.Xml.Linq;
using PulseOffice.Documents.Blocks;
using PulseOffice.Formats.Odf.TextCodecs;
using PulseOffice.Text.Rich;

namespace PulseOffice.Formats.Odf.Odt;

internal sealed class OdtCellDirections : OdtXml
{
    private readonly OdfTextLayouts _layouts = new();

    public IEnumerable<XAttribute> Write(CellTextDirection direction)
    {
        var flow = direction switch
        {
            CellTextDirection.TopToBottom => TextFlow.Vertical,
            CellTextDirection.BottomToTop => TextFlow.Vertical270,
            _ => TextFlow.Horizontal,
        };
        if (flow == TextFlow.Horizontal) return [];
        var attributes = _layouts.Write(new TextLayout { Flow = flow }).OfType<XAttribute>().ToList();
        if (direction == CellTextDirection.BottomToTop)
            attributes.AddRange([new XAttribute(Style + "rotation-angle", "90"), new XAttribute(Pt + "text-direction", "bottom-to-top")]);
        return attributes;
    }

    public CellTextDirection Read(XElement? properties)
    {
        if ((string?)properties?.Attribute(Pt + "text-direction") == "bottom-to-top") return CellTextDirection.BottomToTop;
        switch (_layouts.Read(properties)?.Flow)
        {
            case TextFlow.Vertical270: return CellTextDirection.BottomToTop;
            case TextFlow.Vertical or TextFlow.EastAsianVertical or TextFlow.MongolianVertical or TextFlow.Stacked or TextFlow.StackedRightToLeft: return CellTextDirection.TopToBottom;
        }
        if (!double.TryParse((string?)properties?.Attribute(Style + "rotation-angle"), NumberStyles.Float, CultureInfo.InvariantCulture, out var angle) || !double.IsFinite(angle)) return CellTextDirection.Horizontal;
        var turned = (Math.Round(angle) % 360 + 360) % 360;
        return turned switch
        {
            90 => CellTextDirection.BottomToTop,
            270 => CellTextDirection.TopToBottom,
            _ => CellTextDirection.Horizontal,
        };
    }
}
