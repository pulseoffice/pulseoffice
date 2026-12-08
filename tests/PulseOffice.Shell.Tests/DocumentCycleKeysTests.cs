using Avalonia.Input;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class DocumentCycleKeysTests
{
    private readonly DocumentCycleKeys _keys = new();

    [Fact]
    public void Control_tab_cycles_forward_and_control_shift_tab_backward()
    {
        Assert.Equal(DocumentCycleKeys.NextDocument, _keys.CommandFor(new KeyEventArgs { Key = Key.Tab, KeyModifiers = KeyModifiers.Control }));
        Assert.Equal(DocumentCycleKeys.PreviousDocument,
            _keys.CommandFor(new KeyEventArgs { Key = Key.Tab, KeyModifiers = KeyModifiers.Control | KeyModifiers.Shift }));
    }

    [Fact]
    public void Plain_tab_handled_keys_and_other_chords_do_not_cycle()
    {
        Assert.Null(_keys.CommandFor(new KeyEventArgs { Key = Key.Tab }));
        Assert.Null(_keys.CommandFor(new KeyEventArgs { Key = Key.Tab, KeyModifiers = KeyModifiers.Shift }));
        Assert.Null(_keys.CommandFor(new KeyEventArgs { Key = Key.Tab, KeyModifiers = KeyModifiers.Control, Handled = true }));
        Assert.Null(_keys.CommandFor(new KeyEventArgs { Key = Key.Tab, KeyModifiers = KeyModifiers.Control | KeyModifiers.Alt }));
        Assert.Null(_keys.CommandFor(new KeyEventArgs { Key = Key.Q, KeyModifiers = KeyModifiers.Control }));
    }
}
