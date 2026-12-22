using Avalonia.Input;
using Microsoft.Extensions.Logging;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Shortcuts;

public interface IShortcutDispatcher
{
    CommandDefinition? Resolve(KeyEventArgs key, CommandContext context);

}

public sealed class ShortcutDispatcher(
    CommandRegistry registry,
    PulseOffice.Platform.IKeyboardCharacters? characters = null,
    Microsoft.Extensions.Logging.ILogger<ShortcutDispatcher>? logger = null) : IShortcutDispatcher
{
    private readonly CommandRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly Dictionary<string, ShortcutGesture?> _parsed = [];
    private readonly HashSet<Key> _reportedDigits = [];

    public CommandDefinition? Resolve(KeyEventArgs key, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return null;

        if (key.KeyModifiers == KeyModifiers.None && key.Key is not (>= Key.F1 and <= Key.F24)) return null;

        return (TypesEquals(key) ? Find(context, gesture => IsEquals(gesture, key.KeyModifiers)) : null) ?? Find(context, gesture => gesture.Matches(key));
    }

    private CommandDefinition? Find(CommandContext context, Func<ShortcutGesture, bool> matches)
    {
        foreach (var (gesture, command) in _registry.ActiveGestures(context))
            if (GestureOf(gesture) is { } parsed && matches(parsed))
                return command;

        return null;
    }

    private bool TypesEquals(KeyEventArgs key)
    {
        if (key.Key is Key.OemPlus or Key.Add || (key.KeyModifiers & ~KeyModifiers.Shift) == KeyModifiers.None) return false;
        if (key.KeySymbol == "=") return true;
        if (!key.KeyModifiers.HasFlag(KeyModifiers.Shift) || key.Key is not (>= Key.D0 and <= Key.D9)) return false;
        var shifted = characters?.OfShiftedDigit(key.Key - Key.D0);
        if (_reportedDigits.Add(key.Key))
            logger?.LogInformation("Shortcut key {Key} with {Modifiers}, symbol {Symbol}, shifted digit gives {Shifted}", key.Key, key.KeyModifiers, key.KeySymbol, shifted);
        return shifted == '=';
    }

    private bool IsEquals(ShortcutGesture gesture, KeyModifiers typed) =>
        gesture.Key == Key.OemPlus && gesture.Modifiers == (typed & ~KeyModifiers.Shift);

    private ShortcutGesture? GestureOf(string text)
    {
        if (_parsed.TryGetValue(text, out var cached)) return cached;

        cached = ShortcutGesture.Parse(text);
        _parsed[text] = cached;

        return cached;
    }
}
