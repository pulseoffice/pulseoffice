using PulseOffice.Documents.Objects;
using PulseOffice.Foundation.Units;

namespace PulseOffice.Formats.Interchange.Text.Rtf;

internal sealed class RtfShapeFloat
{
    private HorizontalRelation _horizontal = HorizontalRelation.Column;
    private VerticalRelation _vertical = VerticalRelation.Paragraph;

    public WrapMode? Wrap { get; private set; }

    public bool Apply(string word, int value)
    {
        switch (word)
        {
            case "shpwr":
                Wrap = value switch
                {
                    1 => WrapMode.TopAndBottom,
                    2 => WrapMode.Parallel,
                    4 => WrapMode.Optimal,
                    _ => WrapMode.Through,
                };
                return true;
            case "shpbxpage": _horizontal = HorizontalRelation.Page; return true;
            case "shpbxmargin": _horizontal = HorizontalRelation.Margin; return true;
            case "shpbxcolumn": _horizontal = HorizontalRelation.Column; return true;
            case "shpbypage": _vertical = VerticalRelation.Page; return true;
            case "shpbymargin": _vertical = VerticalRelation.Margin; return true;
            case "shpbypara": _vertical = VerticalRelation.Paragraph; return true;
            default: return false;
        }
    }

    public ObjectPlacement Placement(Twip x, Twip y) => new(x, y) { Horizontal = _horizontal, Vertical = _vertical };
}
