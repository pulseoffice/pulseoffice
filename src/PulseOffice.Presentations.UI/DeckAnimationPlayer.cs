using PulseOffice.Document.Tables;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using PulseOffice.Localization;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Theming;
using PulseOffice.UI.Icons;
using PulseOffice.UI.Theming;
using System;
using System.Linq;
using PulseOffice.Text.Rich;

namespace PulseOffice.Presentations.UI;

internal sealed class DeckAnimationPlayer(DeckViewState state, IAnimationScheduler scheduler)
{
    private readonly DeckViewState _state = state;
    private readonly SlideView _canvas = state.Canvas;
    private readonly IAnimationScheduler _scheduler = scheduler.ForPictures();

    private Avalonia.Threading.DispatcherTimer? _playTimer;
    private System.Diagnostics.Stopwatch? _playClock;
    private IReadOnlyList<ScheduledEffect> _playSchedule = [];

    public void TogglePlay()
    {
        if (_playTimer is not null) { StopPlay(); return; }
        if (_state.Current is not { } slide || slide.Animations.Count == 0) return;
        Start(slide, _scheduler.Schedule(slide), 0);
    }

    public void PlayFrom(string effectId)
    {
        StopPlay();
        if (_state.Current is not { } slide) return;
        var schedule = _scheduler.Schedule(slide);
        var from = schedule.FirstOrDefault(scheduled => scheduled.Effect.Id == effectId);
        if (from.Effect is null) return;
        Start(slide, schedule, Math.Max(0, from.StartMs - from.Effect.DelayMs));
    }

    public void Preview(AnimationEffect effect)
    {
        StopPlay();
        if (_state.Current is not { } slide) return;
        _previewing = true;
        Start(slide, _scheduler.Schedule([effect with { Trigger = AnimationTrigger.WithPrevious, DelayMs = 0, Repeat = 1, RepeatUntil = AnimationRepeatEnd.Count, TriggerShapeId = null }]), 0);
    }

    private void Start(Slide slide, IReadOnlyList<ScheduledEffect> schedule, int offsetMs)
    {
        _playSlide = slide;
        _playSchedule = schedule;
        var total = _scheduler.Duration(_playSchedule) + 400;

        _playClock = System.Diagnostics.Stopwatch.StartNew();
        _canvas.PlaybackVisual = id => _scheduler.VisualAt(id, _playSchedule, offsetMs + (int)_playClock.ElapsedMilliseconds);

        _playTimer = new Avalonia.Threading.DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(16),
        };
        _playTimer.Tick += (_, _) =>
        {
            _canvas.InvalidateVisual();
            if (_playClock is null || offsetMs + _playClock.ElapsedMilliseconds >= total) StopPlay();
        };
        _playTimer.Start();
    }

    public bool IsPlaying => _playTimer is not null;

    public bool IsPreviewing => _previewing && _playTimer is not null;

    public void EndPreview()
    {
        if (_previewing) StopPlay();
    }

    private bool _previewing;

    private Slide? _playSlide;

    public void StopPlay()
    {
        _previewing = false;
        _playSlide = null;
        _playTimer?.Stop();
        _playTimer = null;
        _playClock = null;
        _canvas.PlaybackVisual = null;
        _canvas.InvalidateVisual();
    }

    public bool PlaysOther(Slide? slide) => _playTimer is not null && !ReferenceEquals(_playSlide, slide);
}
