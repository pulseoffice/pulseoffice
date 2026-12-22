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
            new CommandDefinition { Id = new CommandId("test.subscript"), DefaultGesture = "Ctrl+Plus", Execute = (_, _) => Task.CompletedTask },
            new CommandDefinition { Id = new CommandId("test.body"), DefaultGesture = "Ctrl+Shift+0", Execute = (_, _) => Task.CompletedTask },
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

    [Fact]
    public void The_typed_equals_wins_over_a_shifted_digit_shortcut_on_the_same_key()
    {
        Assert.Equal("test.subscript", Resolve(Key.D0, KeyModifiers.Control | KeyModifiers.Shift, keyboard: new ItalianKeyboard()));
        Assert.Equal("test.body", Resolve(Key.D0, KeyModifiers.Control | KeyModifiers.Shift));
    }

    private sealed class FakeLayout(IReadOnlyDictionary<int, string?> shifted) : IKeyboardLayoutQuery
    {
        public string? Shifted(int virtualKey) => shifted.GetValueOrDefault(virtualKey);
    }

    [Fact]
    public void The_Windows_layout_path_reads_the_shifted_zero_through_the_layout_query()
    {
        var italian = new LayoutKeyboardCharacters(new FakeLayout(new Dictionary<int, string?> { [0x30] = "=", [0x39] = ")" }));

        Assert.Equal('=', italian.OfShiftedDigit(0));
        Assert.Equal("test.subscript", Resolve(Key.D0, KeyModifiers.Control | KeyModifiers.Shift, keyboard: italian));
        Assert.Equal("test.nine", Resolve(Key.D9, KeyModifiers.Alt | KeyModifiers.Shift, keyboard: italian));
    }

    [Fact]
    public void A_dead_key_or_a_ligature_on_the_shifted_digit_is_no_character()
    {
        var layout = new LayoutKeyboardCharacters(new FakeLayout(new Dictionary<int, string?> { [0x30] = "=)", [0x31] = null }));

        Assert.Null(layout.OfShiftedDigit(0));
        Assert.Null(layout.OfShiftedDigit(1));
        Assert.Equal("test.body", Resolve(Key.D0, KeyModifiers.Control | KeyModifiers.Shift, keyboard: layout));
    }

    private sealed class CountingLogger : Microsoft.Extensions.Logging.ILogger<ShortcutDispatcher>
    {
        public int Informations { get; private set; }
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(Microsoft.Extensions.Logging.LogLevel logLevel) => true;
        public void Log<TState>(Microsoft.Extensions.Logging.LogLevel logLevel, Microsoft.Extensions.Logging.EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            if (logLevel == Microsoft.Extensions.Logging.LogLevel.Information) Informations++;
        }
    }

    [Fact]
    public void What_a_shifted_digit_gives_is_logged_once_per_digit()
    {
        var logger = new CountingLogger();
        var dispatcher = new ShortcutDispatcher(new CommandRegistry(new TextCatalog(UiLanguage.English)), new ItalianKeyboard(), logger);
        var context = new CommandContext(ModuleKind.Shell, SelectionKind.None, DocumentState.None);
        KeyEventArgs Zero() => new() { RoutedEvent = InputElement.KeyDownEvent, Key = Key.D0, KeyModifiers = KeyModifiers.Control | KeyModifiers.Shift };

        dispatcher.Resolve(Zero(), context);
        dispatcher.Resolve(Zero(), context);

        Assert.Equal(1, logger.Informations);
    }
}
