using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Microsoft.Extensions.Logging;
using PulseOffice.Exchange;
using PulseOffice.Foundation.Modules;
using PulseOffice.UI.Controls.Services;

namespace PulseOffice.Shell;

public interface IExchangeDragDrop
{
    void AcceptDrops(Window window);

    void Attach(Control view, ModuleKind module);

    bool IsDragGesture(KeyModifiers modifiers);

    Task<bool> DropAsync(IAsyncDataTransfer transfer, CancellationToken ct = default);
}

public sealed class ExchangeDragDrop(
    IObjectExchange exchange,
    IExchangeDataTransfers transfers,
    IDocumentWorkspace workspace,
    IDragPictureOverlay overlay,
    ILogger<ExchangeDragDrop> logger) : IExchangeDragDrop
{
    private const KeyModifiers Gesture = KeyModifiers.Control | KeyModifiers.Alt;

    public void AcceptDrops(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        DragDrop.SetAllowDrop(window, true);
        window.AddHandler(DragDrop.DragEnterEvent, (_, e) => overlay.Move(window, e.GetPosition(window)), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(DragDrop.DragOverEvent, (_, e) => overlay.Move(window, e.GetPosition(window)), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(DragDrop.DragLeaveEvent, (_, _) => overlay.Hide(), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(DragDrop.DropEvent, (_, _) => overlay.Hide(), RoutingStrategies.Bubble, handledEventsToo: true);
        window.AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            if (e.Handled || e.DataTransfer.Contains(DataFormat.File) || Target() is null) return;
            e.DragEffects = DragDropEffects.Copy;
            e.Handled = true;
        });
        window.AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            if (e.Handled || e.DataTransfer.Contains(DataFormat.File) || Target() is null || e.DataTransfer is not IAsyncDataTransfer transfer) return;
            e.Handled = true;
            var aim = workspace.Active?.View as IDropPointTarget;
            if (aim is Visual visual) aim.AimDrop(e.GetPosition(visual));
            try
            {
                await DropAsync(transfer).ConfigureAwait(true);
            }
            finally
            {
                aim?.EndDrop();
            }
        });
        FollowDocuments();
    }

    private bool _followsDocuments;

    private void FollowDocuments()
    {
        if (_followsDocuments) return;
        _followsDocuments = true;
        workspace.DocumentOpened += OnDocumentOpened;
        foreach (var document in workspace.Documents) Attach(document.View, document.Module);
    }

    private void OnDocumentOpened(object? sender, OpenDocument document) => Attach(document.View, document.Module);

    public void Attach(Control view, ModuleKind module)
    {
        ArgumentNullException.ThrowIfNull(view);
        view.AddHandler(InputElement.PointerPressedEvent, async (_, e) =>
        {
            if (!IsDragGesture(e.KeyModifiers) || !exchange.CanCopy(module) || exchange.Capture(module) is not { IsEmpty: false } package) return;
            e.Handled = true;
            logger.LogInformation("Dragging exchange package {Id} out of {Module}", package.Id, module);
            overlay.Begin(package);
            try
            {
                await DragDrop.DoDragDropAsync(e, transfers.Write(exchange.Publishable(package)), DragDropEffects.Copy).ConfigureAwait(true);
            }
            finally
            {
                overlay.End();
            }
        }, RoutingStrategies.Tunnel);
    }

    public bool IsDragGesture(KeyModifiers modifiers) => (modifiers & Gesture) == Gesture;

    public async Task<bool> DropAsync(IAsyncDataTransfer transfer, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(transfer);
        if (Target() is not { } module) return false;
        var representations = await transfers.ReadAsync(transfer).ConfigureAwait(true);
        if (representations.Count == 0) return false;
        return exchange.Receive(module, exchange.Recognize(representations));
    }

    private ModuleKind? Target() =>
        workspace.Active is { IsReadOnly: false, IsLoading: false, Module: not ModuleKind.Shell } active && exchange.CanPaste(active.Module) ? active.Module : null;
}
