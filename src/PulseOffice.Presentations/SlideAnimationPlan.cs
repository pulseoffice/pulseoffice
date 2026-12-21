namespace PulseOffice.Presentations;

public sealed class SlideAnimationPlan
{
    private readonly IAnimationScheduler _scheduler;
    private readonly Dictionary<string, IReadOnlyList<ScheduledEffect>> _triggered = new(StringComparer.Ordinal);

    public SlideAnimationPlan(Slide slide, IAnimationScheduler scheduler)
    {
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(scheduler);
        _scheduler = scheduler;
        Slide = slide;
        Count = slide.Animations.Count;
        Main = scheduler.Schedule(slide);
        foreach (var trigger in slide.Animations.Where(effect => effect.IsTriggered).Select(effect => effect.TriggerShapeId!).Distinct(StringComparer.Ordinal))
            _triggered[trigger] = scheduler.ScheduleTriggered(slide, trigger);
    }

    public Slide Slide { get; }

    public int Count { get; }

    public IReadOnlyList<ScheduledEffect> Main { get; }

    public IReadOnlyCollection<string> Triggers => _triggered.Keys;

    public bool NeedsVisuals => _triggered.Count > 0 || Main.Any(scheduled => scheduled.Effect.Category == AnimationCategory.Entrance);

    public IReadOnlyList<(int StartMs, int EndMs)> TriggerGroups(string triggerShapeId) =>
        _triggered.TryGetValue(triggerShapeId, out var schedule) ? _scheduler.TriggerGroups(schedule) : [];

    public IReadOnlyList<ScheduledEffect> Triggered(string triggerShapeId) => _triggered.GetValueOrDefault(triggerShapeId, []);

    public bool LoopsAt(int mainTimeMs) => _scheduler.LoopsAt(Main, mainTimeMs);

    public ElementVisual VisualAt(string elementId, int mainTimeMs, Func<string, int> triggerTimeMs, int loopElapsedMs = 0)
    {
        ArgumentNullException.ThrowIfNull(triggerTimeMs);
        var inMain = Main.Any(scheduled => scheduled.Effect.TargetId == elementId);
        foreach (var (trigger, schedule) in _triggered)
        {
            if (schedule.All(scheduled => scheduled.Effect.TargetId != elementId)) continue;
            var time = triggerTimeMs(trigger);
            if (time >= 0 || !inMain) return _scheduler.VisualAt(elementId, schedule, time);
        }
        return _scheduler.VisualAt(elementId, Main, mainTimeMs, loopElapsedMs);
    }
}
