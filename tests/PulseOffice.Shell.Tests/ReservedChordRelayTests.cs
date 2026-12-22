using Avalonia.Input;
using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class ReservedChordRelayTests
{
    private sealed class PlainChrome : IWindowChrome, IWindowChromeProvider
    {
        public MenuPlacement MenuPlacement => MenuPlacement.InTitleBar;
        public double LeadingInset => 0;
        public double TrailingInset => 0;
        public bool ShowsTitleText => true;
        public bool DrawsCaptionButtons => false;
        public bool DrawsWindowShadow => false;
        public IWindowChrome Current => this;
    }

    [Fact]
    public void A_reserved_chord_becomes_the_key_and_modifiers_the_shortcuts_expect()
    {
        var relay = new ReservedChordRelay(new PlainChrome());

        Assert.Equal(Key.D0, relay.KeyOf(0x30));
        Assert.Equal(Key.D9, relay.KeyOf(0x39));
        Assert.Equal(Key.A, relay.KeyOf(0x41));
        Assert.Equal(Key.Space, relay.KeyOf(0x20));
        Assert.Null(relay.KeyOf(0xBC));
        Assert.Equal(KeyModifiers.Control | KeyModifiers.Shift, relay.ModifiersOf(new ReservedChord(true, true, false, 0x30)));
    }
}
