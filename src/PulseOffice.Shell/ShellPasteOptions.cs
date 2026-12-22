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

    public ShellPasteOptions(IPasteOptionsOffer offer, IDocumentWorkspace workspace, ITextCatalog texts, IIconCatalog? icons)
    {
        _offer = offer;
        _workspace = workspace;
        _button = new PasteOptionsButton(offer, texts, icons, Pasted);
        _button.AttachedToVisualTree += (_, _) =>
        {
            workspace.ActiveChanged += OnActiveChanged;
            offer.Changed += OnOfferChanged;
            workspace.ContextChanged += OnContextChanged;
        };
        _button.DetachedFromVisualTree += (_, _) =>
        {
            workspace.ActiveChanged -= OnActiveChanged;
            offer.Changed -= OnOfferChanged;
            workspace.ContextChanged -= OnContextChanged;
        };
    }

    private void OnActiveChanged(object? sender, OpenDocument e)
    {
        if (Pasted()) _offer.Dismiss();
        else _button.Follow();
    }

    private void OnOfferChanged(object? sender, EventArgs e)
    {
        _offeredSelection = null;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => _offeredSelection = Pasted() ? Selection() : null, Avalonia.Threading.DispatcherPriority.Background);
    }

    private void OnContextChanged(object? sender, EventArgs e)
    {
        if (_offeredSelection is { } offered && Pasted() && offered != Selection()) _offer.Dismiss();
    }

    private readonly IDocumentWorkspace _workspace;

    private (PulseOffice.UI.Commands.SelectionKind Kind, string? Object)? _offeredSelection;

    private bool Pasted() =>
        _offer.IsOffered && _offer.History is { } history && ReferenceEquals(_workspace.Active?.History, history);

    private (PulseOffice.UI.Commands.SelectionKind Kind, string? Object) Selection() =>
        (_workspace.Context.Selection, _workspace.Context.SelectedObject);

    public Control View => _button;

    public void KeyDown(KeyEventArgs e)
    {
        _controlAlone = e.Key is Key.LeftCtrl or Key.RightCtrl && (e.KeyModifiers & ~KeyModifiers.Control) == KeyModifiers.None;
        if (e.Key == Key.Escape && _button.IsVisible) _offer.Dismiss();
    }

    public void KeyUp(KeyEventArgs e)
    {
        if (e.Key is not (Key.LeftCtrl or Key.RightCtrl) || !_controlAlone) return;
        _controlAlone = false;
        if (_button.IsVisible) _button.Open();
    }
}
