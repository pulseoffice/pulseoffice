using System.Runtime.CompilerServices;
using Avalonia.Controls;

namespace PulseOffice.Shell;

public interface IFullScreenMode
{
    bool IsOn(Window window);

    void Enter(Window window);

    bool Leave(Window window);
}

public sealed class FullScreenMode : IFullScreenMode
{
    private readonly ConditionalWeakTable<Window, StrongBox<WindowState>> _before = new();

    public bool IsOn(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        return window.WindowState == WindowState.FullScreen;
    }

    public void Enter(Window window)
    {
        if (IsOn(window)) return;
        _before.AddOrUpdate(window, new StrongBox<WindowState>(window.WindowState));
        window.WindowState = WindowState.FullScreen;
    }

    public bool Leave(Window window)
    {
        if (!IsOn(window)) return false;
        window.WindowState = _before.TryGetValue(window, out var before) && before.Value == WindowState.Maximized
            ? WindowState.Maximized
            : WindowState.Normal;
        _before.Remove(window);
        return true;
    }
}
