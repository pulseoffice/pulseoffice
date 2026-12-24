namespace PulseOffice.Presentations;

public enum AdvanceResult
{
    RevealedStep,
    ChangedSlide,
    Finished,
    None,
}

public sealed class PresentationController
{
    private readonly List<Slide> _slides;
    private readonly IAnimationScheduler _scheduler;
    private readonly List<int> _stepCounts;
    private readonly bool _ignoreSteps;
    private readonly Dictionary<(Slide Slide, string MediaId), int> _mediaLengths = [];
    private readonly Dictionary<string, int> _triggerSteps = new(StringComparer.Ordinal);
    private SlideAnimationPlan? _plan;
    private int _slideIndex;

    public PresentationController(Presentation deck, IAnimationScheduler scheduler, int startIndex = 0)
        : this(deck?.Slides ?? throw new ArgumentNullException(nameof(deck)), scheduler, startIndex)
    {
    }

    public PresentationController(IReadOnlyList<Slide> slides, IAnimationScheduler scheduler, int startIndex = 0, bool ignoreSteps = false, bool learnsMediaLengths = false)
    {
        ArgumentNullException.ThrowIfNull(slides);
        ArgumentNullException.ThrowIfNull(scheduler);

        _slides = [.. slides];
        _scheduler = learnsMediaLengths ? scheduler.Knowing(MediaLength) : scheduler;
        _ignoreSteps = ignoreSteps;
        _stepCounts = ignoreSteps ? [.. slides.Select(_ => 0)] : [.. slides.Select(StepsOf)];

        SlideIndex = Math.Clamp(startIndex, 0, Math.Max(0, slides.Count - 1));
        StepIndex = -1;
    }

    public int SlideIndex
    {
        get => _slideIndex;
        private set
        {
            if (value != _slideIndex) _triggerSteps.Clear();
            _slideIndex = value;
        }
    }

    public int StepIndex { get; private set; }

    public IReadOnlyList<Slide> Slides => _slides;

    public int Admit(Slide slide, int position)
    {
        ArgumentNullException.ThrowIfNull(slide);
        var existing = _slides.IndexOf(slide);
        if (existing >= 0) return existing;

        var at = Math.Clamp(position, 0, _slides.Count);
        _slides.Insert(at, slide);
        _stepCounts.Insert(at, _ignoreSteps ? 0 : StepsOf(slide));
        if (_slides.Count > 1 && at <= _slideIndex) _slideIndex++;
        return at;
    }

    public Slide? Current => _slides.Count > 0 ? _slides[SlideIndex] : null;

    public int CurrentStepCount() => _slides.Count == 0 ? 0 : _stepCounts[SlideIndex];

    public bool AtStart => SlideIndex == 0 && StepIndex <= -1;

    public bool IsEmpty => _slides.Count == 0;

    public bool AtEnd => _slides.Count == 0 || (SlideIndex >= _slides.Count - 1
        && StepIndex >= _stepCounts[SlideIndex] - 1);

    public bool ClickAdvances(bool manualShow, bool kiosk = false) =>
        !kiosk && (manualShow || StepIndex < CurrentStepCount() - 1 || Current?.Transition is not { AdvancesOnClick: false });

    public AdvanceResult Advance()
    {
        if (_slides.Count == 0) return AdvanceResult.None;

        if (StepIndex < _stepCounts[SlideIndex] - 1)
        {
            StepIndex++;
            return AdvanceResult.RevealedStep;
        }

        if (SlideIndex < _slides.Count - 1)
        {
            SlideIndex++;
            StepIndex = -1;
            return AdvanceResult.ChangedSlide;
        }

        return AdvanceResult.Finished;
    }

    public AdvanceResult Back()
    {
        if (_slides.Count == 0) return AdvanceResult.None;

        if (StepIndex > -1)
        {
            StepIndex--;
            return AdvanceResult.RevealedStep;
        }

        if (SlideIndex > 0)
        {
            SlideIndex--;
            StepIndex = _stepCounts[SlideIndex] - 1;
            return AdvanceResult.ChangedSlide;
        }

        return AdvanceResult.None;
    }

    public void GoTo(int slideIndex)
    {
        if (_slides.Count == 0) return;

        SlideIndex = Math.Clamp(slideIndex, 0, _slides.Count - 1);
        StepIndex = -1;
        _triggerSteps.Clear();
    }

    public SlideAnimationPlan? Plan => Current is { } slide ? PlanOf(slide) : null;

    public SlideAnimationPlan PlanOf(Slide slide)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (_plan is { } plan && ReferenceEquals(plan.Slide, slide) && plan.Count == slide.Animations.Count) return plan;
        if (!ReferenceEquals(slide, Current)) return new SlideAnimationPlan(slide, _scheduler);
        _plan = new SlideAnimationPlan(slide, _scheduler);
        return _plan;
    }

    public bool LearnMediaLength(Slide slide, string mediaId, int lengthMs)
    {
        ArgumentNullException.ThrowIfNull(slide);
        if (!_mediaLengths.TryAdd((slide, mediaId), Math.Clamp(lengthMs, 1, AnimationEffect.LongestTimingMs))) return false;
        if (!slide.Animations.Any(effect => effect.PlaysForUnknownTime && effect.TargetId == mediaId)) return false;
        if (ReferenceEquals(_plan?.Slide, slide)) _plan = null;
        return true;
    }

    private int? MediaLength(Slide slide, AnimationEffect effect) =>
        _mediaLengths.TryGetValue((slide, effect.TargetId), out var known) ? known
            : slide.Find(effect.TargetId) is MediaElement { Hidden: false } ? AnimationEffect.LongestTimingMs
            : null;

    public (int StartMs, int EndMs)? StepWindow(string? triggerShapeId)
    {
        if (triggerShapeId is null) return StepIndex < 0 ? EntryWindow() : CurrentStepWindow();
        if (Plan is not { } plan || !_triggerSteps.TryGetValue(triggerShapeId, out var step)) return null;
        var groups = plan.TriggerGroups(triggerShapeId);
        return step < groups.Count ? groups[step] : null;
    }

    public int? MediaStartMs(string mediaId, string? triggerShapeId) => Plan is not { } plan ? null
        : (triggerShapeId is null ? plan.Main : plan.Triggered(triggerShapeId))
            .Where(scheduled => PlaysItself(scheduled.Effect, mediaId)).Select(scheduled => (int?)scheduled.StartMs).FirstOrDefault();

    public bool IsTrigger(string elementId) =>
        !_ignoreSteps && Plan is { } plan && plan.Triggers.Contains(elementId, StringComparer.Ordinal);

    public (int StartMs, int EndMs)? Trigger(string elementId)
    {
        if (!IsTrigger(elementId)) return null;
        var groups = Plan!.TriggerGroups(elementId);
        if (groups.Count == 0) return null;
        var step = _triggerSteps.TryGetValue(elementId, out var last) && last + 1 < groups.Count ? last + 1 : 0;
        _triggerSteps[elementId] = step;
        return groups[step];
    }

    public int TriggeredTimeMs(string triggerShapeId)
    {
        if (Plan is not { } plan || !_triggerSteps.TryGetValue(triggerShapeId, out var step)) return -1;
        var groups = plan.TriggerGroups(triggerShapeId);
        return step < groups.Count ? groups[step].EndMs : -1;
    }

    public ElementVisual VisualAt(string elementId, int mainTimeMs, string? liveTrigger = null, int liveTimeMs = -1, int loopElapsedMs = 0) =>
        Plan is not { } plan ? ElementVisual.Shown
            : plan.VisualAt(elementId, mainTimeMs, trigger => string.Equals(trigger, liveTrigger, StringComparison.Ordinal) ? liveTimeMs : TriggeredTimeMs(trigger), loopElapsedMs);

    public Func<string, ElementVisual> VisualsAt(int mainTimeMs, string? liveTrigger = null, int liveTimeMs = -1, int loopElapsedMs = 0)
    {
        if (Plan is not { } plan) return _ => ElementVisual.Shown;
        var steps = new Dictionary<string, int>(_triggerSteps, StringComparer.Ordinal);
        int Triggered(string trigger)
        {
            if (string.Equals(trigger, liveTrigger, StringComparison.Ordinal)) return liveTimeMs;
            if (!steps.TryGetValue(trigger, out var step)) return -1;
            var groups = plan.TriggerGroups(trigger);
            return step < groups.Count ? groups[step].EndMs : -1;
        }
        return id => plan.VisualAt(id, mainTimeMs, Triggered, loopElapsedMs);
    }

    public IReadOnlyList<string> SoundsIn((int StartMs, int EndMs) window) =>
        Plan is not { } plan ? []
            : [.. plan.Main.Where(scheduled => scheduled.StartMs >= window.StartMs && scheduled.StartMs <= window.EndMs)
                .Select(scheduled => scheduled.Effect.SoundPath).OfType<string>().Where(path => path.Length > 0).Distinct(StringComparer.Ordinal)];

    public ShowCueTrack CuesIn((int StartMs, int EndMs) window, string? triggerShapeId = null) =>
        Plan is not { } plan ? ShowCueTrack.Empty
            : new ShowCueTrack(triggerShapeId is null ? plan.Main : plan.Triggered(triggerShapeId), window);

    public ShowCueTrack EntryCues() =>
        Plan is { } plan && _scheduler.EntryGroup(plan.Main) is { } window ? CuesIn(window) : ShowCueTrack.Empty;

    public IReadOnlyList<string> MediaNotStartedAt(int mainTimeMs) =>
        Plan is not { } plan ? []
            : [.. plan.Main.Where(scheduled => scheduled.Effect is { Category: AnimationCategory.Media, Preset: MediaPresets.Play })
                .GroupBy(scheduled => scheduled.Effect.TargetId, StringComparer.Ordinal)
                .Where(plays => plays.All(play => play.StartMs > mainTimeMs))
                .Select(plays => plays.Key)];

    public bool TriggersPassOver(string mediaId) =>
        IsTrigger(mediaId) && Plan!.Triggered(mediaId).Any(scheduled => !PlaysItself(scheduled.Effect, mediaId));

    public bool TriggersItself(string mediaId) =>
        IsTrigger(mediaId) && Plan!.Triggered(mediaId).Any(scheduled => scheduled.Effect.Category == AnimationCategory.Media && scheduled.Effect.TargetId == mediaId);

    private bool PlaysItself(AnimationEffect effect, string mediaId) =>
        effect is { Category: AnimationCategory.Media, Preset: MediaPresets.Play } && effect.TargetId == mediaId;

    public bool LoopsAt(int mainTimeMs) => !_ignoreSteps && Plan is { } plan && plan.LoopsAt(mainTimeMs);

    public (int StartMs, int EndMs)? CurrentStepWindow()
    {
        if (Current is not { } slide || StepIndex < 0) return null;

        var groups = _scheduler.ClickGroups(_scheduler.Schedule(slide));
        return StepIndex < groups.Count ? groups[StepIndex] : null;
    }

    public (int StartMs, int EndMs)? EntryWindow()
    {
        if (Current is not { } slide || StepIndex >= 0) return null;
        return _scheduler.EntryGroup(_scheduler.Schedule(slide));
    }

    public int FrozenTimeMs()
    {
        if (Current is not { } slide) return -1;

        var schedule = _scheduler.Schedule(slide);
        if (StepIndex < 0) return _scheduler.EntryGroup(schedule)?.EndMs ?? -1;

        var groups = _scheduler.ClickGroups(schedule);
        return StepIndex < groups.Count ? groups[StepIndex].EndMs : -1;
    }

    private int StepsOf(Slide slide)
    {
        var groups = _scheduler.ClickGroups(_scheduler.Schedule(slide));
        return groups.Count;
    }
}
