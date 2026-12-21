using Avalonia.Controls;
using Avalonia.Input;

namespace PulseOffice.Shell;

public sealed class FullScreenEscape(IFullScreenMode fullScreen)
{
    public bool TryLeave(Window window, KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(window);
        ArgumentNullException.ThrowIfNull(e);
        if (e.Handled || e.Key != Key.Escape || e.KeyModifiers != KeyModifiers.None) return false;
        if (!fullScreen.Leave(window)) return false;
        e.Handled = true;
        return true;
    }
}
