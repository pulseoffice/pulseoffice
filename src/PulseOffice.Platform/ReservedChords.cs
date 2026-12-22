namespace PulseOffice.Platform;

public readonly record struct ReservedChord(bool Control, bool Shift, bool Alt, int VirtualKey);

public interface IReservedChordInput
{
    void Listen(nint window);

    ReservedChord? Pressed(nint rawInput);
}
