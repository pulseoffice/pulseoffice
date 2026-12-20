using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Localization;
using PulseOffice.UI.Controls.Exchange;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;

namespace PulseOffice.Shell;

internal sealed class ShellPasteOptions
{
    private readonly IPasteOptionsOffer _offer;
    private readonly PasteOptionsButton _button;
    private bool _controlAlone;

    public ShellPasteOptions(IPasteOptionsOffer offer, IDocumentWorkspace workspace, ITextCatalog texts, IIconCatalog? icons, DesignTokens.Metrics metrics)
    {
        _offer = offer;
        _button = new PasteOptionsButton(offer, texts, icons, metrics);
        workspace.ActiveChanged += (_, _) => offer.Dismiss();
    }

    public Control View => _button;

    public void KeyDown(KeyEventArgs e)
    {
        _controlAlone = e.Key is Key.LeftCtrl or Key.RightCtrl && e.KeyModifiers == KeyModifiers.Control;
        if (e.Key == Key.Escape && _button.IsVisible) _offer.Dismiss();
    }

    public void KeyUp(KeyEventArgs e)
    {
        if (e.Key is not (Key.LeftCtrl or Key.RightCtrl) || !_controlAlone) return;
        _controlAlone = false;
        if (_button.IsVisible) _button.Open();
    }
}
