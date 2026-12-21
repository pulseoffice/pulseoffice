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

public sealed class WindowsKeyboardCharacters : IKeyboardCharacters
{
    private const int ShiftKey = 0x10;
    private const byte Pressed = 0x80;
    private const uint KeepKeyboardState = 4;

    public char? OfShiftedDigit(int digit)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(digit, 0);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(digit, 9);

        var layout = GetKeyboardLayout(0);
        var key = (uint)('0' + digit);
        var state = new byte[256];
        state[ShiftKey] = Pressed;
        var text = new char[8];
        return ToUnicodeEx(key, MapVirtualKeyEx(key, 0, layout), state, text, text.Length, KeepKeyboardState, layout) == 1 ? text[0] : null;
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
    public IKeyboardCharacters Current { get; } = host.IsWindows ? new WindowsKeyboardCharacters() : new UnknownKeyboardCharacters();
}
