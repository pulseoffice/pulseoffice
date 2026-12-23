using PulseOffice.Shell;
using PulseOffice.UI.Commands;

namespace PulseOffice.Desktop.Composition;

public sealed class ShellSurfaceRefresher(
    IShellWindowHost windows,
    CommandExecutor executor,
    PulseOffice.Presentations.UI.IActiveDeckContext deck)
{
    private bool _stopped;

    public int Refreshes { get; private set; }

    public void Start(CommandRegistry registry, RecentDocumentsCoordinator recent)
    {
        recent.CommandsChanged += (_, _) => Refresh();
        registry.BindingsChanged += (_, _) => Refresh();
        executor.Executed += (_, _) => Post();
        deck.Changed += (_, _) => Post();
    }

    public void Stop() => _stopped = true;

    private void Post()
    {
        if (_stopped) return;
        Avalonia.Threading.Dispatcher.UIThread.Post(Refresh);
    }

    private void Refresh()
    {
        if (_stopped) return;
        Refreshes++;
        foreach (var shown in windows.Windows.OfType<ShellWindow>()) shown.RefreshSurfaces();
    }
}
