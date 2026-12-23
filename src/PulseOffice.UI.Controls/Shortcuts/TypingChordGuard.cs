using Avalonia.Input;
using Avalonia.Interactivity;

namespace PulseOffice.UI.Controls.Shortcuts;

public sealed class TypingChordGuard
{
    private bool _chord;

    public void Attach(InputElement surface)
    {
        ArgumentNullException.ThrowIfNull(surface);
        surface.AddHandler(InputElement.KeyDownEvent, (_, e) => _chord = e.Handled || IsChord(e.KeyModifiers, OptionComposes()), RoutingStrategies.Tunnel, handledEventsToo: true);
        surface.AddHandler(InputElement.KeyUpEvent, (_, _) => _chord = false, RoutingStrategies.Tunnel, handledEventsToo: true);
    }

    public bool Rejects(TextInputEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        var chord = _chord;
        _chord = false;
        return chord || string.IsNullOrEmpty(e.Text) || e.Text.All(char.IsControl);
    }

    public static bool IsChord(KeyModifiers modifiers, bool optionComposes)
    {
        if (modifiers.HasFlag(KeyModifiers.Meta)) return true;
        var control = modifiers.HasFlag(KeyModifiers.Control);
        var alt = modifiers.HasFlag(KeyModifiers.Alt);
        return control ? !alt : alt && !optionComposes;
    }

    private static bool OptionComposes() =>
        Avalonia.Application.Current?.PlatformSettings?.HotkeyConfiguration.CommandModifiers == KeyModifiers.Meta;
}
