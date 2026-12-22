namespace PulseOffice.Presentations;

public readonly record struct ScheduledEffect(AnimationEffect Effect, int StartMs, int EndMs, int TriggerMs, int LoopUntilMs = 0, int SpanMs = 0)
{
    public bool LoopsAt(int timeMs) => Effect.RepeatsIndefinitely && timeMs >= StartMs && timeMs < LoopUntilMs;
}

public readonly record struct ElementVisual(double Opacity, double OffsetX, double OffsetY, double Scale, TextReveal Reveal = default)
{
    public static readonly ElementVisual Shown = new(1, 0, 0, 1);

    public static readonly ElementVisual Absent = new(0, 0, 0, 1);

    public IReadOnlyDictionary<int, ElementVisual>? Paragraphs { get; init; }

    public double SlideShiftX { get; init; }

    public double SlideShiftY { get; init; }

    public (double X, double Y)? Stretch { get; init; }

    public bool IsIdentity => Opacity >= 1 && OffsetX == 0 && OffsetY == 0 && Scale == 1 && Reveal.IsWhole && Paragraphs is null && SlideShiftX == 0 && SlideShiftY == 0
        && Stretch is null;

    public ElementVisual OfParagraph(int paragraph) =>
        Paragraphs is { } own && own.TryGetValue(paragraph, out var visual) ? visual : Shown;
}

public interface IAnimationScheduler
{
    IReadOnlyList<ScheduledEffect> Schedule(IReadOnlyList<AnimationEffect> effects);

    IReadOnlyList<ScheduledEffect> ScheduleTriggered(IReadOnlyList<AnimationEffect> effects, string triggerShapeId);

    IReadOnlyList<ScheduledEffect> Schedule(Slide slide);

    IReadOnlyList<ScheduledEffect> ScheduleTriggered(Slide slide, string triggerShapeId);

    IReadOnlyList<(int StartMs, int EndMs)> TriggerGroups(IReadOnlyList<ScheduledEffect> schedule);

    int Duration(IReadOnlyList<ScheduledEffect> schedule);

    IReadOnlyList<(int StartMs, int EndMs)> ClickGroups(IReadOnlyList<ScheduledEffect> schedule);

    (int StartMs, int EndMs)? EntryGroup(IReadOnlyList<ScheduledEffect> schedule);

    ElementVisual VisualAt(string elementId, IReadOnlyList<ScheduledEffect> schedule, int timeMs, int loopElapsedMs = 0);

    bool LoopsAt(IReadOnlyList<ScheduledEffect> schedule, int timeMs);

    bool HasEntrance(string elementId, IReadOnlyList<ScheduledEffect> schedule);

    IAnimationScheduler ForPictures();

    IAnimationScheduler Knowing(Func<Slide, AnimationEffect, int?> mediaLengthMs);
}

public sealed class AnimationScheduler : IAnimationScheduler
{
    private const int ClickGapMs = 500;

    private readonly EffectMotions _motions = new();
    private readonly IMotionPaths _paths;
    private readonly ITextIterationReveal _iteration;
    private readonly bool _mediaTakeTime;
    private readonly Func<Slide, AnimationEffect, int?>? _mediaLengthMs;

    public AnimationScheduler() : this(new TextIterationReveal())
    {
    }

    public AnimationScheduler(ITextIterationReveal iteration, IMotionPaths? paths = null) : this(iteration, paths ?? new MotionPaths(), mediaTakeTime: true)
    {
    }

    private AnimationScheduler(ITextIterationReveal iteration, IMotionPaths paths, bool mediaTakeTime, Func<Slide, AnimationEffect, int?>? mediaLengthMs = null)
    {
        ArgumentNullException.ThrowIfNull(iteration);
        ArgumentNullException.ThrowIfNull(paths);
        _iteration = iteration;
        _paths = paths;
        _mediaTakeTime = mediaTakeTime;
        _mediaLengthMs = mediaLengthMs;
    }

    public IAnimationScheduler ForPictures() => new AnimationScheduler(_iteration, _paths, mediaTakeTime: false);

    public IAnimationScheduler Knowing(Func<Slide, AnimationEffect, int?> mediaLengthMs)
    {
        ArgumentNullException.ThrowIfNull(mediaLengthMs);
        return new AnimationScheduler(_iteration, _paths, _mediaTakeTime, mediaLengthMs);
    }

    public IReadOnlyList<ScheduledEffect> Schedule(IReadOnlyList<AnimationEffect> effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return Plan([.. effects.Where(effect => !effect.IsTriggered)]);
    }

    public IReadOnlyList<ScheduledEffect> ScheduleTriggered(IReadOnlyList<AnimationEffect> effects, string triggerShapeId)
    {
        ArgumentNullException.ThrowIfNull(effects);
        return Plan([.. effects.Where(effect => effect.IsTriggered && string.Equals(effect.TriggerShapeId, triggerShapeId, StringComparison.Ordinal))]);
    }

    public IReadOnlyList<ScheduledEffect> Schedule(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return Plan([.. slide.Animations.Where(effect => !effect.IsTriggered)], slide);
    }

    public IReadOnlyList<ScheduledEffect> ScheduleTriggered(Slide slide, string triggerShapeId)
    {
        ArgumentNullException.ThrowIfNull(slide);
        return Plan([.. slide.Animations.Where(effect => effect.IsTriggered && string.Equals(effect.TriggerShapeId, triggerShapeId, StringComparison.Ordinal))], slide);
    }

    public IReadOnlyList<(int StartMs, int EndMs)> TriggerGroups(IReadOnlyList<ScheduledEffect> schedule) => Groups(schedule);

    private int SpanOf(AnimationEffect effect, Slide? slide)
    {
        var duration = effect.Category == AnimationCategory.Media && !_mediaTakeTime ? 1 : Math.Max(1, effect.DurationMs);
        if (slide is not null && _mediaTakeTime && effect.PlaysForUnknownTime && _mediaLengthMs?.Invoke(slide, effect) is { } length) return Math.Max(1, length);
        if (slide is null || effect.Category is not (AnimationCategory.Entrance or AnimationCategory.Exit)) return duration;
        var unit = _iteration.UnitOf(effect);
        if (unit == TextIterationUnit.None) return duration;
        var target = slide.Elements.FirstOrDefault(element => element.Id == effect.TargetId);
        if (target is null) return duration;
        var units = _iteration.UnitCount(target, unit);
        return Saturated(duration + (long)Interval(effect) * Math.Max(0, units - 1));
    }

    private int Interval(AnimationEffect effect) => _iteration.IntervalMsOf(effect);

    private List<ScheduledEffect> Plan(IReadOnlyList<AnimationEffect> effects, Slide? slide = null)
    {

        var scheduled = new List<ScheduledEffect>(effects.Count);
        var cursor = 0;
        var previousStart = 0;
        var previousEnd = 0;
        var latestEnd = 0;

        foreach (var effect in effects)
        {
            var baseline = effect.Trigger switch
            {
                AnimationTrigger.WithPrevious => previousStart,
                AnimationTrigger.AfterPrevious => previousEnd,
                _ => scheduled.Count == 0 ? cursor : Saturated((long)latestEnd + ClickGapMs),
            };

            var start = Saturated((long)baseline + Math.Max(0, effect.DelayMs));
            var span = SpanOf(effect, slide);
            var end = Saturated(start + (long)span * Math.Max(1, effect.Repeat));

            scheduled.Add(new ScheduledEffect(effect, start, end, baseline, 0, span));

            previousStart = start;
            previousEnd = end;
            latestEnd = Math.Max(latestEnd, end);
            cursor = end;
        }

        return [.. scheduled.Select((entry, index) => entry with { LoopUntilMs = LoopEnd(scheduled, index) })];
    }

    private int LoopEnd(List<ScheduledEffect> scheduled, int index)
    {
        var effect = scheduled[index].Effect;
        if (!effect.RepeatsIndefinitely) return scheduled[index].EndMs;
        if (effect.RepeatUntil == AnimationRepeatEnd.EndOfSlide) return int.MaxValue;
        for (var next = index + 1; next < scheduled.Count; next++)
            if (scheduled[next].Effect.Trigger == AnimationTrigger.OnClick) return scheduled[next].TriggerMs;
        return int.MaxValue;
    }

    private int Saturated(long milliseconds) => (int)Math.Min(int.MaxValue, milliseconds);

    public int Duration(IReadOnlyList<ScheduledEffect> schedule) =>
        schedule.Count == 0 ? 0 : schedule.Max(SettledMs);

    private int SettledMs(ScheduledEffect scheduled) =>
        scheduled.Effect.Category == AnimationCategory.Media ? Saturated(scheduled.StartMs + 1L) : scheduled.EndMs;

    public IReadOnlyList<(int StartMs, int EndMs)> ClickGroups(IReadOnlyList<ScheduledEffect> schedule)
    {
        var groups = Groups(schedule);
        return StartsAutomatically(schedule) ? groups.Skip(1).ToList() : groups;
    }

    public (int StartMs, int EndMs)? EntryGroup(IReadOnlyList<ScheduledEffect> schedule) =>
        StartsAutomatically(schedule) ? Groups(schedule)[0] : null;

    private bool StartsAutomatically(IReadOnlyList<ScheduledEffect> schedule) =>
        schedule.Count > 0 && schedule[0].Effect.Trigger != AnimationTrigger.OnClick;

    private List<(int StartMs, int EndMs)> Groups(IReadOnlyList<ScheduledEffect> schedule)
    {
        var groups = new List<(int StartMs, int EndMs)>();

        foreach (var scheduled in schedule)
        {
            var onClick = scheduled.Effect.Trigger == AnimationTrigger.OnClick;

            if (groups.Count == 0 || onClick)
                groups.Add((Math.Min(scheduled.TriggerMs, scheduled.StartMs), SettledMs(scheduled)));
            else
            {
                var last = groups[^1];
                groups[^1] = (Math.Min(last.StartMs, scheduled.StartMs), Math.Max(last.EndMs, SettledMs(scheduled)));
            }
        }

        return groups;
    }

    public bool HasEntrance(string elementId, IReadOnlyList<ScheduledEffect> schedule) =>
        schedule.Any(s => s.Effect.TargetId == elementId && s.Effect.Category == AnimationCategory.Entrance);

    public bool LoopsAt(IReadOnlyList<ScheduledEffect> schedule, int timeMs) => schedule.Any(scheduled => scheduled.LoopsAt(timeMs));

    public ElementVisual VisualAt(string elementId, IReadOnlyList<ScheduledEffect> schedule, int timeMs, int loopElapsedMs = 0)
    {
        var mine = schedule.Where(s => s.Effect.TargetId == elementId).ToList();
        if (mine.Count == 0) return ElementVisual.Shown;

        var whole = VisualOf(mine.Where(s => s.Effect.Paragraph is null), timeMs, loopElapsedMs);
        var paragraphs = mine.Where(s => s.Effect.Paragraph is >= 0).GroupBy(s => s.Effect.Paragraph!.Value).ToList();
        return paragraphs.Count == 0
            ? whole
            : whole with { Paragraphs = paragraphs.ToDictionary(group => group.Key, group => VisualOf(group, timeMs, loopElapsedMs)) };
    }

    private ElementVisual VisualOf(IEnumerable<ScheduledEffect> mine, int timeMs, int loopElapsedMs)
    {
        var visual = ElementVisual.Shown;
        var appeared = false;

        foreach (var scheduled in mine.OrderBy(s => s.StartMs))
        {
            if (timeMs < scheduled.StartMs)
            {
                if (scheduled.Effect.Category == AnimationCategory.Entrance && !appeared) visual = ElementVisual.Absent;
                continue;
            }

            appeared |= scheduled.Effect.Category is AnimationCategory.Entrance or AnimationCategory.Exit;

            if (scheduled.Effect.Rewind && timeMs >= scheduled.EndMs && !scheduled.LoopsAt(timeMs))
            {
                if (scheduled.Effect.Category == AnimationCategory.Entrance) visual = ElementVisual.Absent;
                continue;
            }

            var progress = scheduled.LoopsAt(timeMs) ? Cycle(scheduled, timeMs + Math.Max(0, loopElapsedMs)) : Progress(scheduled, timeMs);
            if (Iterated(scheduled, timeMs) is { } reveal)
            {
                visual = visual with { Opacity = 1, OffsetX = 0, OffsetY = 0, Scale = 1, Reveal = reveal };
                continue;
            }

            visual = Apply(scheduled.Effect, progress, visual) with { Reveal = default };
        }

        return visual;
    }

    private TextReveal? Iterated(ScheduledEffect scheduled, int timeMs)
    {
        var effect = scheduled.Effect;
        if (effect.Category is not (AnimationCategory.Entrance or AnimationCategory.Exit) || timeMs >= scheduled.EndMs || scheduled.LoopsAt(timeMs)) return null;
        var unit = _iteration.UnitOf(effect);
        if (unit == TextIterationUnit.None) return null;
        var backwards = effect.Native?.Behaviours?.IterateBackwards ?? false;
        var span = Math.Max(1, scheduled.SpanMs > 0 ? scheduled.SpanMs : effect.DurationMs);
        var elapsed = Math.Max(0, timeMs - scheduled.StartMs) % span;
        var motion = _motions.For(effect);
        Func<double, double>? opacity = motion is StillMotion ? null : progress => motion.Visual(progress, ElementVisual.Shown).Opacity;
        Func<double, ElementVisual>? moving = Moves(motion) ? progress => motion.Visual(progress, ElementVisual.Shown) : null;
        return new TextReveal(unit, backwards, effect.Category == AnimationCategory.Exit, elapsed, Interval(effect), Math.Max(1, effect.DurationMs), opacity, moving);
    }

    private bool Moves(EffectMotion motion)
    {
        if (motion is StillMotion) return false;
        return new[] { 0.0, 0.5, 1.0 }.Select(progress => motion.Visual(progress, ElementVisual.Shown))
            .Any(visual => visual.OffsetX != 0 || visual.OffsetY != 0 || visual.Scale != 1);
    }

    private double Progress(ScheduledEffect scheduled, int timeMs)
    {
        if (timeMs <= scheduled.StartMs) return 0;
        if (timeMs >= scheduled.EndMs) return 1;

        var iteration = Math.Max(1, scheduled.SpanMs > 0 ? scheduled.SpanMs : scheduled.Effect.DurationMs);
        return (double)((timeMs - scheduled.StartMs) % iteration) / iteration;
    }

    private double Cycle(ScheduledEffect scheduled, long timeMs)
    {
        if (timeMs <= scheduled.StartMs) return 0;
        var iteration = Math.Max(1, scheduled.Effect.DurationMs);
        var remainder = (timeMs - scheduled.StartMs) % iteration;
        return remainder == 0 ? 1 : (double)remainder / iteration;
    }

    private ElementVisual Apply(AnimationEffect effect, double progress, ElementVisual current)
    {
        if (effect.Category != AnimationCategory.MotionPath) return _motions.For(effect).Visual(progress, current);
        var eased = progress <= 0 ? 0 : progress >= 1 ? 1 : progress * progress * (3 - 2 * progress);
        var point = _paths.At(effect, eased);
        return current with { SlideShiftX = current.SlideShiftX + point.X, SlideShiftY = current.SlideShiftY + point.Y };
    }
}

internal sealed class EffectMotions
{
    private readonly IReadOnlyList<EffectMotion> _motions =
    [
        new FlyMotion(AnimationCategory.Entrance, "fly-in", entering: true, dx: 0, dy: 240),
        new FlyMotion(AnimationCategory.Entrance, "fly-in-left", entering: true, dx: -320, dy: 0),
        new ZoomInMotion(),
        new FadeMotion(AnimationCategory.Entrance, entering: true),
        new FlyMotion(AnimationCategory.Exit, "fly-out", entering: false, dx: 0, dy: 240),
        new FadeMotion(AnimationCategory.Exit, entering: false),
        new GrowMotion(),
        new PulseMotion(),
        new PathMotion(),
    ];

    private readonly EffectMotion _still = new StillMotion();

    public EffectMotion For(AnimationEffect effect) =>
        _motions.FirstOrDefault(motion => motion.Category == effect.Category && motion.Preset == effect.Preset)
        ?? _motions.FirstOrDefault(motion => motion.Category == effect.Category && motion.Preset is null)
        ?? _still;
}

internal abstract class EffectMotion
{
    public abstract AnimationCategory Category { get; }

    public virtual string? Preset => null;

    public ElementVisual Visual(double progress, ElementVisual current) => Shape(progress, Ease(progress), current);

    protected abstract ElementVisual Shape(double progress, double eased, ElementVisual current);

    private double Ease(double t) => t <= 0 ? 0 : t >= 1 ? 1 : t * t * (3 - 2 * t);
}

internal sealed class FadeMotion(AnimationCategory category, bool entering) : EffectMotion
{
    public override AnimationCategory Category => category;

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) =>
        new(entering ? eased : 1 - eased, 0, 0, 1);
}

internal sealed class FlyMotion(AnimationCategory category, string preset, bool entering, double dx, double dy) : EffectMotion
{
    public override AnimationCategory Category => category;

    public override string? Preset => preset;

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) =>
        entering
            ? new(Math.Min(1, eased * 1.5), (1 - eased) * dx, (1 - eased) * dy, 1)
            : new(Math.Max(0, 1 - eased * 1.5), eased * dx, eased * dy, 1);
}

internal sealed class ZoomInMotion : EffectMotion
{
    public override AnimationCategory Category => AnimationCategory.Entrance;

    public override string? Preset => "zoom";

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) => new(eased, 0, 0, 0.4 + 0.6 * eased);
}

internal sealed class GrowMotion : EffectMotion
{
    public override AnimationCategory Category => AnimationCategory.Emphasis;

    public override string? Preset => "grow";

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) =>
        current with { Scale = 1 + 0.25 * Math.Sin(progress * Math.PI) };
}

internal sealed class PulseMotion : EffectMotion
{
    public override AnimationCategory Category => AnimationCategory.Emphasis;

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) =>
        current with { Opacity = Math.Min(current.Opacity, 1 - 0.6 * Math.Sin(progress * Math.PI)) };
}

internal sealed class PathMotion : EffectMotion
{
    public override AnimationCategory Category => AnimationCategory.MotionPath;

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) => current with { OffsetX = current.OffsetX + eased * 200 };
}

internal sealed class StillMotion : EffectMotion
{
    public override AnimationCategory Category => AnimationCategory.Entrance;

    protected override ElementVisual Shape(double progress, double eased, ElementVisual current) => current;
}
