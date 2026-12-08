using Avalonia.Input;

namespace PulseOffice.Shell;

public sealed class DocumentCycleKeys
{
    public const string NextDocument = "shell.window.nextDocument";
    public const string PreviousDocument = "shell.window.previousDocument";

    public string? CommandFor(KeyEventArgs e)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Handled || e.Key != Key.Tab) return null;
        return e.KeyModifiers switch
        {
            KeyModifiers.Control => NextDocument,
            KeyModifiers.Control | KeyModifiers.Shift => PreviousDocument,
            _ => null,
        };
    }
}
