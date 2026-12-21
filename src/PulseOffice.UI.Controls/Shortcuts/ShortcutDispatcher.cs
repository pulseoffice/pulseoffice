using Avalonia.Input;
using PulseOffice.UI.Commands;

namespace PulseOffice.UI.Controls.Shortcuts;

public interface IShortcutDispatcher
{
    CommandDefinition? Resolve(KeyEventArgs key, CommandContext context);

}

public sealed class ShortcutDispatcher(CommandRegistry registry, PulseOffice.Platform.IKeyboardCharacters? characters = null) : IShortcutDispatcher
{
    private readonly CommandRegistry _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    private readonly Dictionary<string, ShortcutGesture?> _parsed = [];

    public CommandDefinition? Resolve(KeyEventArgs key, CommandContext context)
    {
        ArgumentNullException.ThrowIfNull(key);

        if (key.Key is Key.LeftCtrl or Key.RightCtrl or Key.LeftShift or Key.RightShift
            or Key.LeftAlt or Key.RightAlt or Key.LWin or Key.RWin) return null;

        if (key.KeyModifiers == KeyModifiers.None && key.Key is not (>= Key.F1 and <= Key.F24)) return null;

        return Find(context, gesture => gesture.Matches(key)) ?? (TypesEquals(key) ? Find(context, gesture => IsEquals(gesture, key.KeyModifiers)) : null);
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
        return key.KeyModifiers.HasFlag(KeyModifiers.Shift) && key.Key is >= Key.D0 and <= Key.D9 && characters?.OfShiftedDigit(key.Key - Key.D0) == '=';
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
