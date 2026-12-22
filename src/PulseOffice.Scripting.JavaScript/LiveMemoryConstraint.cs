using Jint;
using Jint.Runtime;

namespace PulseOffice.Scripting.JavaScript;

public sealed class LiveMemoryConstraint(long limitBytes) : Constraint
{
    private const int ChecksBetweenSamples = 4096;

    private long _baseline;
    private int _countdown;

    public override void Check()
    {
        if (--_countdown > 0) return;
        _countdown = ChecksBetweenSamples;
        if (GC.GetTotalMemory(false) - _baseline <= limitBytes) return;
        if (GC.GetTotalMemory(true) - _baseline > limitBytes)
            throw new MemoryLimitExceededException($"Script used more than {limitBytes} bytes of live memory");
    }

    public override void Reset()
    {
        _baseline = GC.GetTotalMemory(false);
        _countdown = ChecksBetweenSamples;
    }
}
