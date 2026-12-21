namespace PulseOffice.Presentations;

public sealed class ShowCueTrack
{
    private readonly Queue<ScheduledEffect> _waiting;

    public ShowCueTrack(IEnumerable<ScheduledEffect> schedule, (int StartMs, int EndMs) window)
    {
        ArgumentNullException.ThrowIfNull(schedule);
        _waiting = new Queue<ScheduledEffect>(schedule
            .Where(scheduled => scheduled.Effect.Category == AnimationCategory.Media && scheduled.StartMs >= window.StartMs && scheduled.StartMs <= window.EndMs)
            .OrderBy(scheduled => scheduled.StartMs));
    }

    public static ShowCueTrack Empty { get; } = new([], (0, 0));

    public IReadOnlyList<AnimationEffect> Due(int timeMs)
    {
        var due = new List<AnimationEffect>();
        while (_waiting.TryPeek(out var next) && next.StartMs <= timeMs) due.Add(_waiting.Dequeue().Effect);
        return due;
    }

    public IReadOnlyList<AnimationEffect> Rest() => Due(int.MaxValue);
}
