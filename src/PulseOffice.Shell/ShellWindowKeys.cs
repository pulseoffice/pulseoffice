using Avalonia.Controls;
using Avalonia.Input;
using PulseOffice.Shell.Surfaces;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls;
using PulseOffice.UI.Controls.Navigation;
using PulseOffice.UI.Controls.Services;
using PulseOffice.UI.Controls.Shortcuts;
using PulseOffice.UI.Controls.Text;

namespace PulseOffice.Shell;

internal sealed record ShellWindowKeyParts(
    RibbonView Ribbon, Panel WorkspaceHost, SidePanelView SidePanel, StatusBarView StatusBar,
    ShellPasteOptions? PasteOptions, Func<CommandContext> Context, Action<OpenDocument> FocusDocument);

internal sealed class ShellWindowKeys(
    Window window,
    ShellWindowKeyParts parts,
    IInterfaceLock interfaceLock,
    ITextEditingRouter textEditing,
    DialogHost dialogHost,
    CommandSurfaceFactory surfaces,
    IShortcutDispatcher shortcuts,
    IDocumentKeyScope keys,
    IWindowRegionCycle regionCycle,
    IDocumentWorkspace workspace,
    IFullScreenMode fullScreen)
{
    private readonly FullScreenEscape _fullScreenEscape = new(fullScreen);

    private readonly DocumentCycleKeys _documentCycleKeys = new();

    public void PreviewKeyDown(object? sender, KeyEventArgs e)
    {
        parts.PasteOptions?.KeyDown(e);
        if (interfaceLock.IsLocked)
        {
            e.Handled = true;
            return;
        }
        if (CyclesDocuments(e) || textEditing.IsEditingText(window)) return;

        KeyDown(sender, e);
    }

    public void UnhandledKeyDown(object? sender, KeyEventArgs e)
    {
        if (interfaceLock.IsLocked || dialogHost.IsDialogOpen) return;
        _fullScreenEscape.TryLeave(window, e);
    }

    public void KeyDown(object? sender, KeyEventArgs e)
    {
        if (interfaceLock.IsLocked)
        {
            e.Handled = true;
            return;
        }
        if (e.Handled || dialogHost.IsDialogOpen) return;
        if (MovesBetweenRibbonAndDocument(e))
        {
            e.Handled = true;
            return;
        }
        if (!keys.Allows(e, window)) return;

        if (shortcuts.Resolve(e, parts.Context()) is not { } command) return;

        e.Handled = true;
        surfaces.Execute(command, parts.Context());
    }

    private bool CyclesDocuments(KeyEventArgs e)
    {
        if (dialogHost.IsDialogOpen || _documentCycleKeys.CommandFor(e) is not { } id) return false;
        e.Handled = true;
        if (surfaces.FindCommand(id) is { } command) surfaces.Execute(command, parts.Context());
        return true;
    }

    private bool MovesBetweenRibbonAndDocument(KeyEventArgs e)
    {
        var inRibbon = parts.Ribbon.IsKeyboardFocusWithin;
        if (e.Key == Key.F6 && e.KeyModifiers is KeyModifiers.None or KeyModifiers.Shift)
        {
            regionCycle.Move(Regions(), e.KeyModifiers == KeyModifiers.Shift);
            return true;
        }
        if (e.Key != Key.Escape || !inRibbon || workspace.Active is not { } active) return false;
        parts.FocusDocument(active);
        return true;
    }

    private IReadOnlyList<IWindowRegion> Regions() =>
    [
        new DelegateWindowRegion(() => parts.Ribbon.IsEffectivelyVisible, () => parts.Ribbon.IsKeyboardFocusWithin, parts.Ribbon.FocusTabs),
        .. workspace.Active?.View is IDocumentRegions regions ? regions.Regions : [DocumentRegion()],
        new ControlWindowRegion(parts.SidePanel),
        new ControlWindowRegion(parts.StatusBar),
    ];

    private DelegateWindowRegion DocumentRegion() => new(
        () => workspace.Active is not null,
        () => parts.WorkspaceHost.IsKeyboardFocusWithin,
        () => workspace.Active is { } shown && FocusShown(shown));

    private bool FocusShown(OpenDocument shown)
    {
        parts.FocusDocument(shown);
        return true;
    }
}
