namespace PulseOffice.Platform.Media;

public sealed class MediaDurationValue
{
    public TimeSpan FromHundredNanoseconds(object? value) => value switch
    {
        ulong unsigned when unsigned <= long.MaxValue => TimeSpan.FromTicks((long)unsigned),
        long signed when signed > 0 => TimeSpan.FromTicks(signed),
        uint small => TimeSpan.FromTicks(small),
        int small when small > 0 => TimeSpan.FromTicks(small),
        double real when double.IsFinite(real) && real > 0 && real < long.MaxValue => TimeSpan.FromTicks((long)real),
        _ => TimeSpan.Zero,
    };
}
