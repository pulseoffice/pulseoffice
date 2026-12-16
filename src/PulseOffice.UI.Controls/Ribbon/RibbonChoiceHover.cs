using Avalonia.Controls;

namespace PulseOffice.UI.Controls.Ribbon;

public sealed class RibbonChoiceHover(Action<string?>? hover)
{
    public void Attach(Control tile, string key)
    {
        ArgumentNullException.ThrowIfNull(tile);
        if (hover is null) return;
        tile.PointerEntered += (_, _) => hover(key);
        tile.PointerExited += (_, _) => hover(null);
        tile.GotFocus += (_, _) => hover(key);
        tile.LostFocus += (_, _) => hover(null);
    }
}
