using System.ComponentModel;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Microsoft.Extensions.Logging;

namespace PulseOffice.Shell;

public sealed class ShellWindowCloseGate(
    QuitCoordinator quit,
    IUnsavedChangesGuard guard,
    Func<IShellWindowHost> host,
    IShellWindowFocus focus,
    ILogger<ShellWindowCloseGate> logger)
{
    private readonly HashSet<IShellWindowHandle> _confirmed = new(ReferenceEqualityComparer.Instance);

    public void Intercept(CancelEventArgs args, IShellWindowHandle window, IQuitTarget closeWindow)
    {
        ArgumentNullException.ThrowIfNull(args);
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(closeWindow);

        if (host().Windows.Count <= 1)
        {
            quit.Intercept(args, closeWindow);
            return;
        }

        if (_confirmed.Remove(window)) return;

        var documents = window.Workspace.Documents.ToList();
        foreach (var document in documents) document.CommitPendingEdits();
        if (!documents.Any(document => document.IsModified) && !guard.HasPendingWorkIn(window)) return;

        args.Cancel = true;
        if (window is IShellWindowScopeOwner owner) focus.Focus(owner.Scope);
        window.Activate();
        _ = ConfirmThenCloseAsync(window, documents, closeWindow);
    }

    private async Task ConfirmThenCloseAsync(IShellWindowHandle window, IReadOnlyList<OpenDocument> documents, IQuitTarget closeWindow)
    {
        bool allowed;
        try
        {
            allowed = await guard.ConfirmPendingWorkInAsync(window).ConfigureAwait(true)
                && await guard.ConfirmCloseAsync(documents).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            logger.LogError(ex, "Window close confirmation failed");
            return;
        }

        if (!allowed) return;
        _confirmed.Add(window);
        closeWindow.Quit();
    }
}

public sealed class CloseWindowTarget(Window window) : IQuitTarget
{
    public void Quit() => window.Close();
}

public sealed class ApplicationQuitTarget : IQuitTarget
{
    private bool _requested;

    public bool IsRequested => _requested;

    public void Quit()
    {
        if (_requested) return;
        if (Avalonia.Application.Current?.ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime lifetime) return;
        _requested = true;
        Avalonia.Threading.Dispatcher.UIThread.Post(() => ShutDown(lifetime));
    }

    private static void ShutDown(IClassicDesktopStyleApplicationLifetime lifetime)
    {
        if (lifetime.Windows.Count == 0) return;
        lifetime.TryShutdown();
    }
}

public interface IShellWindowWiring
{
    void Attach(ShellWindow window);
}

public sealed class ShellWindowWiring(
    IDocumentArrivals arrivals, IExchangeDragDrop drops, ShellWindowCloseGate closing, IShellWindowFocus focus, IAppActivations? activations = null) : IShellWindowWiring
{
    public void Attach(ShellWindow window)
    {
        ArgumentNullException.ThrowIfNull(window);
        FocusOnDrop(window, window.Scope);
        arrivals.AcceptDrops(window);
        drops.AcceptDrops(window);
        var target = new CloseWindowTarget(window);
        window.Closing += (_, args) => closing.Intercept(args, window, target);
        if (activations is not null) window.Activated += (_, _) => activations.Raise();
    }

    public void FocusOnDrop(Avalonia.Input.InputElement window, ShellWindowScope scope)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(scope);
        void Claim(object? sender, Avalonia.Input.DragEventArgs e) => focus.Focus(scope);
        window.AddHandler(Avalonia.Input.DragDrop.DragOverEvent, Claim, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
        window.AddHandler(Avalonia.Input.DragDrop.DropEvent, Claim, Avalonia.Interactivity.RoutingStrategies.Bubble, true);
    }
}
