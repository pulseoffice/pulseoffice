using System.Runtime.InteropServices;
using PulseOffice.Platform;

namespace PulseOffice.Platform.Windows;

public interface IImeHotKeyTable
{
    IReadOnlySet<ReservedChord> WithoutTarget();
}

public sealed class ImeHotKeyTable : IImeHotKeyTable
{
    private const uint AltModifier = 0x1;
    private const uint ControlModifier = 0x2;
    private const uint ShiftModifier = 0x4;

    private static readonly (uint First, uint Last)[] HotKeyIds = [(0x10, 0x1F), (0x70, 0x7F), (0x100, 0x11F), (0x200, 0x2FF)];

    public IReadOnlySet<ReservedChord> WithoutTarget()
    {
        var installed = InstalledLayouts();
        var chords = new HashSet<ReservedChord>();
        foreach (var (first, last) in HotKeyIds)
            for (var id = first; id <= last; id++)
            {
                if (!ImmGetHotKey(id, out var modifiers, out var key, out var target) || key == 0) continue;
                if (target != 0 && installed.Contains(target)) continue;
                chords.Add(new ReservedChord((modifiers & ControlModifier) != 0, (modifiers & ShiftModifier) != 0, (modifiers & AltModifier) != 0, (int)key));
            }

        return chords;
    }

    private static HashSet<nint> InstalledLayouts()
    {
        var count = GetKeyboardLayoutList(0, null);
        var layouts = new nint[Math.Max(0, count)];
        if (count > 0) GetKeyboardLayoutList(count, layouts);
        return [.. layouts];
    }

    [DllImport("imm32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool ImmGetHotKey(uint id, out uint modifiers, out uint virtualKey, out nint layout);

    [DllImport("user32.dll")]
    private static extern int GetKeyboardLayoutList(int count, [Out] nint[]? layouts);
}

public sealed class WindowsReservedChordInput(IImeHotKeyTable hotKeys) : IReservedChordInput
{
    private const ushort GenericDesktop = 0x01;
    private const ushort Keyboard = 0x06;
    private const uint InputData = 0x10000003;
    private const uint KeyboardType = 1;
    private const int ControlKey = 0x11;
    private const int ShiftKey = 0x10;
    private const int AltKey = 0x12;

    private readonly ReservedChordPresses _presses = new(hotKeys.WithoutTarget);
    private bool _listening;
    private nint _window;

    public void Listen(nint window)
    {
        _window = window;
        if (_listening || !_presses.Any) return;
        var device = new RawInputDevice { UsagePage = GenericDesktop, Usage = Keyboard, Flags = 0, Target = 0 };
        _listening = RegisterRawInputDevices([device], 1, (uint)Marshal.SizeOf<RawInputDevice>());
    }

    public void Refresh()
    {
        _presses.Refresh();
        if (_window != 0) Listen(_window);
    }

    public ReservedChordPress? Read(nint rawInput)
    {
        var size = (uint)Marshal.SizeOf<RawKeyboardInput>();
        if (GetRawInputData(rawInput, InputData, out var input, ref size, (uint)Marshal.SizeOf<RawInputHeader>()) == uint.MaxValue) return null;
        if (input.Header.Type != KeyboardType) return null;
        return _presses.Key(input.Keyboard.Message, new ReservedChord(Held(ControlKey), Held(ShiftKey), Held(AltKey), input.Keyboard.VirtualKey));
    }

    private static bool Held(int key) => GetKeyState(key) < 0;

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputDevice
    {
        public ushort UsagePage;
        public ushort Usage;
        public uint Flags;
        public nint Target;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawInputHeader
    {
        public uint Type;
        public uint Size;
        public nint Device;
        public nint WParam;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboard
    {
        public ushort MakeCode;
        public ushort Flags;
        public ushort Reserved;
        public ushort VirtualKey;
        public uint Message;
        public uint ExtraInformation;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct RawKeyboardInput
    {
        public RawInputHeader Header;
        public RawKeyboard Keyboard;
    }

    [DllImport("user32.dll", SetLastError = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    private static extern bool RegisterRawInputDevices(RawInputDevice[] devices, uint count, uint size);

    [DllImport("user32.dll")]
    private static extern uint GetRawInputData(nint rawInput, uint command, out RawKeyboardInput data, ref uint size, uint headerSize);

    [DllImport("user32.dll")]
    private static extern short GetKeyState(int key);
}
