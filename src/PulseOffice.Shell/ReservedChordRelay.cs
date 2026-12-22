using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Microsoft.Extensions.Logging;
using PulseOffice.Platform;

namespace PulseOffice.Shell;

public interface IReservedChordRelay
{
    void Attach(Window window);
}

public sealed class ReservedChordRelay(IWindowChromeProvider chrome, ILogger<ReservedChordRelay>? logger = null) : IReservedChordRelay
{
    private const uint RawInputMessage = 0x00FF;
    private const uint InputLanguageChangedMessage = 0x0051;
    private const uint SettingChangedMessage = 0x001A;
    private const int FirstDigitKey = 0x30;
    private const int FirstLetterKey = 0x41;
    private const int SpaceKey = 0x20;

    public void Attach(Window window)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (chrome.Current.ReservedChords is not { } input) return;
        window.Opened += (_, _) =>
        {
            if (window.TryGetPlatformHandle() is not { HandleDescriptor: "HWND" } handle) return;
            input.Listen(handle.Handle);
            Win32Properties.AddWndProcHookCallback(window, (nint _, uint message, nint _, nint lParam, ref bool _) =>
            {
                if (message is InputLanguageChangedMessage or SettingChangedMessage) input.Refresh();
                else if (message == RawInputMessage && window.IsActive && input.Read(lParam) is { } press && KeyOf(press.Chord.VirtualKey) is { } key)
                    Dispatcher.UIThread.Post(() => Raise(window, press, key));
                return 0;
            });
        };
    }

    public Key? KeyOf(int virtualKey) => virtualKey switch
    {
        >= FirstDigitKey and <= FirstDigitKey + 9 => Key.D0 + (virtualKey - FirstDigitKey),
        >= FirstLetterKey and <= FirstLetterKey + 25 => Key.A + (virtualKey - FirstLetterKey),
        SpaceKey => Key.Space,
        _ => null,
    };

    public KeyModifiers ModifiersOf(ReservedChord chord) =>
        (chord.Control ? KeyModifiers.Control : KeyModifiers.None)
        | (chord.Shift ? KeyModifiers.Shift : KeyModifiers.None)
        | (chord.Alt ? KeyModifiers.Alt : KeyModifiers.None);

    private void Raise(Window window, ReservedChordPress press, Key key)
    {
        ArgumentNullException.ThrowIfNull(window);
        if (press.IsDown)
            logger?.LogInformation("Relaying key chord {Key} with {Modifiers} that the system reserves for an input method that is not installed", key, ModifiersOf(press.Chord));
        var target = window.FocusManager?.GetFocusedElement() as Interactive ?? window;
        target.RaiseEvent(new KeyEventArgs
        {
            RoutedEvent = press.IsDown ? InputElement.KeyDownEvent : InputElement.KeyUpEvent,
            Key = key,
            KeyModifiers = ModifiersOf(press.Chord),
            Source = target,
        });
    }
}
