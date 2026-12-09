namespace PulseOffice.Platform.Media;

public sealed class MediaFramePacer(TimeSpan start)
{
    public static readonly TimeSpan DefaultInterval = TimeSpan.FromSeconds(1 / 30.0);
    private static readonly TimeSpan LongestInterval = TimeSpan.FromSeconds(1);

    private TimeSpan? _previous;
    private TimeSpan _interval = DefaultInterval;

    public TimeSpan Due(TimeSpan stamped)
    {
        TimeSpan due;
        if (_previous is not { } previous)
            due = stamped >= start ? stamped : start;
        else if (stamped > previous && stamped - previous <= LongestInterval)
        {
            _interval = stamped - previous;
            due = stamped;
        }
        else
            due = previous + _interval;

        _previous = due;
        return due;
    }

    public TimeSpan Wait(TimeSpan stamped, TimeSpan position) => Due(stamped) - position;
}
