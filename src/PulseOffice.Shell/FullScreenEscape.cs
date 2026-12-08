using Avalonia.Controls;
using Avalonia.Input;

namespace PulseOffice.Shell;

public sealed class FullScreenEscape
{
    public bool TryLeave(Window window, KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(e);
        if (e.Handled || e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None) return false;
        if (window.WindowState != WindowState.FullScreen) return false;
        window.WindowState = WindowState.Normal;
        e.Handled = true;
        return true;
    }
}
