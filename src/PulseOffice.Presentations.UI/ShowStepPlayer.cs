using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed class ShowStepPlayer(
    PresentationController controller, ShowAnimator animator, ShowMediaStage media, Action<Func<string, ElementVisual>> look, Action freeze, Action settle)
{
    private int _run = -1;
    private string? _trigger;
    private int _startMs;
    private int _timeMs;

    public void PlayStep()
    {
        if (controller.CurrentStepWindow() is { } window) PlayWindow(window);
        else freeze();
    }

    public void PlayWindow((int StartMs, int EndMs) window)
    {
        foreach (var sound in controller.SoundsIn(window)) media.PlaySound(sound, loop: false);
        Run(null, window, window.StartMs, controller.CuesIn(window));
    }

    public void PlayTrigger(string triggerShapeId, (int StartMs, int EndMs) window) =>
        Run(triggerShapeId, window, window.StartMs, controller.CuesIn(window, triggerShapeId));

    public void Learn(ShowMediaLength measured)
    {
        ArgumentNullException.ThrowIfNull(measured);
        var current = ReferenceEquals(measured.Slide, controller.Current);
        var playing = current && animator.IsRunning && animator.Runs == _run;
        var waited = playing && controller.MediaStartMs(measured.MediaId, _trigger) is { } started && started >= _startMs && started <= _timeMs ? _timeMs - started : 0;
        if (!controller.LearnMediaLength(measured.Slide, measured.MediaId, waited + measured.LengthMs) || !current) return;
        if (!animator.IsRunning) settle();
        else if (playing && controller.StepWindow(_trigger) is { } window)
        {
            var time = Math.Clamp(window.StartMs + _timeMs - _startMs, window.StartMs, window.EndMs);
            Run(_trigger, window, time, controller.CuesIn((time + 1, window.EndMs), _trigger));
        }
    }

    private void Run(string? trigger, (int StartMs, int EndMs) window, int fromMs, ShowCueTrack cues)
    {
        var frozen = trigger is null ? 0 : controller.FrozenTimeMs();
        var span = Math.Max(1, window.EndMs - fromMs);
        (_trigger, _startMs, _timeMs) = (trigger, window.StartMs, fromMs);
        animator.Run(span, progress =>
        {
            var time = fromMs + (int)(progress * span);
            _timeMs = time;
            look(id => trigger is null ? controller.VisualAt(id, time) : controller.VisualAt(id, frozen, trigger, time));
            media.Perform(cues.Due(time));
        }, () =>
        {
            if (trigger is null) freeze();
            else look(id => controller.VisualAt(id, frozen));
        });
        _run = animator.Runs;
    }
}
