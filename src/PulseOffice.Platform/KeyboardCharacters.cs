using System.Runtime.InteropServices;

namespace PulseOffice.Platform;

public interface IKeyboardCharacters
{
    char? OfShiftedDigit(int digit);
}

public sealed class UnknownKeyboardCharacters : IKeyboardCharacters
{
    public char? OfShiftedDigit(int digit) => null;
}

public interface IKeyboardLayoutQuery
{
    string? Shifted(int virtualKey);
}

public sealed class LayoutKeyboardCharacters(IKeyboardLayoutQuery layout) : IKeyboardCharacters
{
    private const int FirstDigitKey = 0x30;

    public char? OfShiftedDigit(int digit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digit, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digit, 9);
        return layout.Shifted(FirstDigitKey + digit) is [var single] ? single : null;
    }
}

public sealed class WindowsKeyboardLayoutQuery : IKeyboardLayoutQuery
{
    private const int ShiftKey = 0x10;
    private const byte Pressed = 0x80;
    private const uint KeepKeyboardState = 4;
    private const uint VirtualKeyToScanCode = 0;

    public string? Shifted(int virtualKey)
    {
        var layout = GetKeyboardLayout(0);
        var key = (uint)virtualKey;
        var state = new byte[256];
        state[ShiftKey] = Pressed;
        var text = new char[8];
        var written = ToUnicodeEx(key, MapVirtualKeyEx(key, VirtualKeyToScanCode, layout), state, text, text.Length, KeepKeyboardState, layout);
        return written > 0 ? new string(text, 0, written) : null;
    }

    [DllImport("user32.dll")]
    private static extern IntPtr GetKeyboardLayout(uint thread);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern uint MapVirtualKeyEx(uint code, uint kind, IntPtr layout);

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    private static extern int ToUnicodeEx(uint key, uint scan, byte[] state, [Out] char[] text, int size, uint flags, IntPtr layout);
}

public sealed class KeyboardCharactersProvider(IHostSystem host)
{
    public IKeyboardCharacters Current { get; } = host.IsWindows ? new LayoutKeyboardCharacters(new WindowsKeyboardLayoutQuery()) : new UnknownKeyboardCharacters();
}
