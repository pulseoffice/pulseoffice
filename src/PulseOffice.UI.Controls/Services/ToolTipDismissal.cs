using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;

namespace PulseOffice.UI.Controls.Services;

public interface IToolTipDismissal
{
    void Attach(Window window, ISidePanelHost sidePanel);

    void CloseWithin(Visual root);
}

public sealed class ToolTipDismissal : IToolTipDismissal
{
    public void Attach(Window window, ISidePanelHost sidePanel)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(sidePanel);
        sidePanel.Changed += (_, _) => CloseWithin(window);
        window.Deactivated += (_, _) => CloseWithin(window);
        window.Closing += (_, _) => CloseWithin(window);
    }

    public void CloseWithin(Visual root)
    {
        ArgumentNullException.ThrowIfNull(root);
        foreach (var control in root.GetVisualDescendants().OfType<Control>())
            if (ToolTip.GetIsOpen(control)) ToolTip.SetIsOpen(control, false);
    }
}
