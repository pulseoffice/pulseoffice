namespace PulseOffice.Platform;

public readonly record struct ReservedChord(bool Control, bool Shift, bool Alt, int VirtualKey);

public readonly record struct ReservedChordPress(ReservedChord Chord, bool IsDown);

public interface IReservedChordInput
{
    void Listen(nint window);

    void Refresh();

    ReservedChordPress? Read(nint rawInput);
}

public sealed class ReservedChordPresses(Func<IReadOnlySet<ReservedChord>> table)
{
    private const uint KeyDown = 0x0100;
    private const uint KeyUp = 0x0101;
    private const uint SystemKeyDown = 0x0104;
    private const uint SystemKeyUp = 0x0105;

    private IReadOnlySet<ReservedChord>? _reserved;
    private ReservedChord? _down;

    public bool Any => Reserved.Count > 0;

    private IReadOnlySet<ReservedChord> Reserved => _reserved ??= table();

    public void Refresh()
    {
        _reserved = null;
        _down = null;
    }

    public ReservedChordPress? Key(uint message, ReservedChord held)
    {
        if (message is KeyDown or SystemKeyDown)
        {
            if (!Reserved.Contains(held)) return null;
            _down = held;
            return new ReservedChordPress(held, true);
        }
        if (message is KeyUp or SystemKeyUp && _down is { } down && down.VirtualKey == held.VirtualKey)
        {
            _down = null;
            return new ReservedChordPress(down, false);
        }
        return null;
    }
}
