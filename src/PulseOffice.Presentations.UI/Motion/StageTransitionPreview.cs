using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Theming;

namespace PulseOffice.Presentations.UI.Motion;

public sealed class StageTransitionPreview(Panel stage, SlideView canvas, ISlideImageRenderer images, TransitionStage stages, ISlideRenderer renderer)
{
    private const int MinimumPlayMs = 400;
    private const int MaximumPlayMs = 2000;

    private Panel? _layers;
    private Control? _outgoing;
    private Control? _incoming;
    private ITransitionEffect? _effect;
    private MorphPlan? _morph;
    private DispatcherTimer? _timer;
    private DateTime _started;
    private int _durationMs;
    private Size _size;

    public SlideTransition? Playing { get; private set; }

    public bool IsPlaying => _timer is not null;

    public double Progress { get; private set; }

    public void Play(Presentation deck, Slide slide, SlideTransition transition)
    {
        ArgumentNullException.ThrowIfNull(deck);
        ArgumentNullException.ThrowIfNull(slide);
        ArgumentNullException.ThrowIfNull(transition);
        Stop();
        var target = canvas.Target;
        if (transition.IsNone || target.Width < 1 || target.Height < 1 || !canvas.IsEffectivelyVisible) return;
        _size = target.Size;
        var pixels = Math.Max(1, (int)Math.Ceiling(target.Width));
        var index = deck.Slides.ToList().IndexOf(slide);
        if (transition.Kind == TransitionKind.Morph && index > 0)
        {
            _morph = stages.Morph.Plan(deck.Slides[index - 1], slide);
            _outgoing = Live(deck, deck.Slides[index - 1]);
            _incoming = Live(deck, slide);
        }
        else
        {
            _outgoing = index > 0 ? Picture(images.Render(deck, deck.Slides[index - 1], pixels)) : new Border().Themed(Border.BackgroundProperty, PulseOffice.UI.Theming.Palette.Keys.Canvas);
            _incoming = Picture(images.Render(deck, slide, pixels));
        }
        _layers = new Panel
        {
            ClipToBounds = true,
            IsHitTestVisible = false,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Left,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Top,
            Width = target.Width,
            Height = target.Height,
            Margin = new Thickness(target.X + canvas.Bounds.X, target.Y + canvas.Bounds.Y, 0, 0),
            Children = { _outgoing, _incoming },
        };
        stage.Children.Add(_layers);
        _effect = stages.EffectFor(transition);
        _durationMs = Math.Clamp(transition.DurationMs, MinimumPlayMs, MaximumPlayMs);
        Playing = transition;
        _started = DateTime.UtcNow;
        ShowAt(0);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
        _timer.Tick += (_, _) => Advance();
        _timer.Start();
    }

    public void Stop()
    {
        _timer?.Stop();
        _timer = null;
        Playing = null;
        if (_layers is { } layers) stage.Children.Remove(layers);
        _layers = null;
        _outgoing = null;
        _incoming = null;
        _effect = null;
        _morph = null;
    }

    public void ShowAt(double progress)
    {
        if (_effect is null || _outgoing is null || _incoming is null) return;
        Progress = Math.Clamp(progress, 0, 1);
        if (_morph is { } morph && _outgoing is SlideView leaving && _incoming is SlideView entering)
        {
            var (outgoing, incoming) = stages.MorphVisuals(morph, Progress);
            leaving.PlaybackVisual = outgoing;
            entering.PlaybackVisual = incoming;
            leaving.InvalidateVisual();
            entering.InvalidateVisual();
        }
        var frame = _effect.At(Progress);
        if (_layers is not null) _layers.Background = stages.Veil(frame);
        stages.Apply(_outgoing, frame.Outgoing, _size);
        stages.Apply(_incoming, frame.Incoming, _size);
        _outgoing.ZIndex = frame.OutgoingOnTop ? 1 : 0;
        _incoming.ZIndex = frame.OutgoingOnTop ? 0 : 1;
    }

    private void Advance()
    {
        var elapsed = (DateTime.UtcNow - _started).TotalMilliseconds;
        if (elapsed >= _durationMs) Stop();
        else ShowAt(elapsed / _durationMs);
    }

    private SlideView Live(Presentation deck, Slide slide)
    {
        var view = new SlideView(renderer)
        {
            Deck = deck,
            Padding = 0,
            ShowsPrompts = false,
            Width = _size.Width,
            Height = _size.Height,
            IsHitTestVisible = false,
        };
        new ShowSlideSetup().Show(view, deck, slide);
        return view;
    }

    private Control Picture(Avalonia.Media.Imaging.Bitmap bitmap) =>
        new Image { Source = bitmap, Stretch = Stretch.Fill, Width = _size.Width, Height = _size.Height };
}
