using Avalonia.Input;
using PulseOffice.Foundation.Modules;
using PulseOffice.Localization;
using PulseOffice.Platform;
using PulseOffice.UI.Commands;
using PulseOffice.UI.Controls.Shortcuts;
using Xunit;

namespace PulseOffice.UI.Controls.Tests;

public sealed class W22EqualsShortcutTests
{
    private sealed class ItalianKeyboard : IKeyboardCharacters
    {
        public char? OfShiftedDigit(int digit) => digit == 0 ? '=' : '!';
    }

    private string? Resolve(Key key, KeyModifiers modifiers, string? symbol = null, IKeyboardCharacters? keyboard = null)
    {
        var registry = new CommandRegistry(new TextCatalog(UiLanguage.English));
        registry.RegisterRange(
        [
            new CommandDefinition { Id = new CommandId("test.sum"), DefaultGesture = "Alt+Plus", Execute = (_, _) => Task.CompletedTask },
            new CommandDefinition { Id = new CommandId("test.nine"), DefaultGesture = "Alt+Shift+9", Execute = (_, _) => Task.CompletedTask },
        ]);
        var args = new KeyEventArgs { RoutedEvent = InputElement.KeyDownEvent, Key = key, KeyModifiers = modifiers, KeySymbol = symbol };
        return new ShortcutDispatcher(registry, keyboard).Resolve(args, new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.None))?.Id.Value;
    }

    [Fact]
    public void Equals_is_found_on_the_shifted_zero_of_an_Italian_keyboard()
    {
        Assert.Equal("test.sum", Resolve(Key.D0, KeyModifiers.Alt | KeyModifiers.Shift, keyboard: new ItalianKeyboard()));
        Assert.Equal("test.sum", Resolve(Key.D0, KeyModifiers.Alt | KeyModifiers.Shift, symbol: "="));
        Assert.Equal("test.sum", Resolve(Key.OemPlus, KeyModifiers.Alt));
    }

    [Fact]
    public void Other_shifted_digits_keep_their_own_shortcuts()
    {
        Assert.Null(Resolve(Key.D0, KeyModifiers.Alt | KeyModifiers.Shift));
        Assert.Equal("test.nine", Resolve(Key.D9, KeyModifiers.Alt | KeyModifiers.Shift, keyboard: new ItalianKeyboard()));
        Assert.Null(Resolve(Key.D0, KeyModifiers.Shift, symbol: "="));
    }
}
