using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives.PopupPositioning;

namespace PulseOffice.UI.Controls.Links;

public interface ILinkTips
{
    string? Text(string? link, string? tip);

    void Show(Control target, string? text, Rect? beside = null);
}

public sealed class LinkTips(PulseOffice.Localization.ITextCatalog? texts = null) : ILinkTips
{
    private const double Gap = 4;

    public string? Text(string? link, string? tip) =>
        link is not { Length: > 0 } ? null : tip is { Length: > 0 } ? tip : Destination(link);

    private string Destination(string link)
    {
        if (texts is null || link.Length < 2 || link[0] != '#') return link;
        var bar = link.LastIndexOf('|');
        var name = Uri.UnescapeDataString(bar > 1 ? link[1..bar] : link[1..]);
        return texts.Format("link.tip.goTo", name);
    }

    public void Show(Control target, string? text, Rect? beside = null)
    {
        ArgumentNullException.ThrowIfNull(target);
        if (Equals(ToolTip.GetTip(target), text)) return;
        ToolTip.SetIsOpen(target, false);
        ToolTip.SetPlacement(target, beside is null ? PlacementMode.Pointer : PlacementMode.Custom);
        ToolTip.SetCustomPopupPlacementCallback(target, beside is { } rect ? placement => Place(placement, target, rect) : null);
        ToolTip.SetTip(target, text);
        ToolTip.SetIsOpen(target, text is not null);
    }

    private void Place(CustomPopupPlacement placement, Control target, Rect beside)
    {
        var origin = TopLevel.GetTopLevel(target) is { } top && target.TranslatePoint(beside.TopLeft, top) is { } point ? point : beside.TopLeft;
        placement.AnchorRectangle = new Rect(origin, beside.Size);
        placement.Anchor = PopupAnchor.TopRight;
        placement.Gravity = PopupGravity.BottomRight;
        placement.Offset = new Point(Gap, 0);
        placement.ConstraintAdjustment = PopupPositionerConstraintAdjustment.FlipX | PopupPositionerConstraintAdjustment.SlideY;
    }
}
