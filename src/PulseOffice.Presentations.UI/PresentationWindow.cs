using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public sealed class PresentationWindow : Window, IShowSteering
{
    private readonly Presentation _deck;
    private readonly ShowPlaylist _playlists = new();
    private readonly PresentationController _controller;
    private readonly ISlideRenderer _renderer;
    private readonly bool _loop;
    private readonly bool _withoutAnimation;
    private readonly bool _manualAdvance;
    private readonly bool _kiosk;
    private readonly ShowLoopClock _loopClock;
    private readonly ShowAnimator _animator = new();
    private readonly ShowWindowPlacement _placement;

    private readonly SlideView _front;
    private readonly SlideView _back;
    private readonly Panel _stage;
    private readonly TransitionStage _transitions = new();
    private readonly ShowPointerGestures _gestures = new();

    private readonly ShowPointerTools _pointer;
    private readonly ShowControls? _controls;
    private readonly ShowKeypad _keypad = new();
    private readonly ShowCurtainCaption _caption;
    private readonly TextBlock _endMessage = new()
    {
        Foreground = new SolidColorBrush(Color.FromRgb(200, 200, 200)),
        FontSize = 20,
        Margin = new Thickness(24),
        HorizontalAlignment = HorizontalAlignment.Center,
        VerticalAlignment = VerticalAlignment.Top,
        IsVisible = false,
    };
    private readonly Border _curtain = new() { IsVisible = false, IsHitTestVisible = false, ZIndex = 5 };
    private int _arrivedSlideIndex = -1;

    private readonly bool _rehearse;
    private readonly ShowRehearsalClock _rehearsal = new();

    private DispatcherTimer? _autoAdvance;

    public event EventHandler? SlideChanged;

    public event EventHandler<IReadOnlyDictionary<string, int>>? RehearsalFinished;

    private IReadOnlyList<Slide> Playlist => _controller.Slides;

    public void FinishStep() => _animator.Finish();

    public Slide? CurrentSlide => _controller.Current;

    public Slide? NextSlide => _controller.SlideIndex + 1 < Playlist.Count
        ? Playlist[_controller.SlideIndex + 1]
        : null;

    public int SlideNumber => _controller.SlideIndex + 1;

    public int SlideTotal => Playlist.Count;

    private readonly PulseOffice.Document.Forms.IFormControlInteraction? _forms;
    private readonly PulseOffice.UI.Controls.Forms.IFormControlFieldEditor? _fieldEditor;
    private readonly PulseOffice.UI.Controls.Links.ILinkTips? _linkTips;
    private readonly IDeckLinkTips? _deckLinkTips;
    private readonly Action<Slide, SlideElement>? _controlChanged;
    private readonly Func<string, Task>? _runMacro;
    private readonly IShowMessages? _messages;
    private readonly Action<string, bool>? _linkFailed;

    private readonly ShowMediaStage _media;
    private readonly ShowStepPlayer _steps;
    private readonly ShowAnnouncer _announcer;

    public string Announcement => _announcer.Message;

    public PresentationWindow(Presentation deck, IAnimationScheduler scheduler, ISlideRenderer renderer, PresentationOptions options)
    {
        _deck = deck;
        _renderer = renderer;
        _loop = options.Loop;
        _rehearse = options.Rehearse;
        _withoutAnimation = options.WithoutAnimation;
        _manualAdvance = options.ManualAdvance;
        _kiosk = options.Kiosk;
        _loopClock = new ShowLoopClock(options.Kiosk, options.LoopPauseMs, options.KioskRestartMs);
        _placement = new ShowWindowPlacement(options.MonitorIndex, options.Windowed);
        _forms = options.Forms;
        _fieldEditor = options.FieldEditor;
        _linkTips = options.LinkTips;
        _deckLinkTips = options.DeckLinkTips;
        _controlChanged = options.ControlChanged;
        _runMacro = options.RunMacro;
        _messages = options.Messages;
        _linkFailed = options.LinkFailed;
        _pointer = new ShowPointerTools(new SolidColorBrush(ParseColor(options.PenColor)));
        _pointer.Changed += (_, _) => Cursor = _pointer.Cursor;
        _caption = new ShowCurtainCaption(_endMessage, options.EndOfShowText, options.Texts?["deck.present.pauseCountdown"]);
        _curtain.Child = _endMessage;
        _announcer = new ShowAnnouncer(options.Texts, options.EndOfShowText);
        _controller = new PresentationController([.. options.Playlist is { Count: > 0 } list ? list : deck.Slides], scheduler, options.StartIndex, ignoreSteps: _withoutAnimation, learnsMediaLengths: options.Media is not null && !_withoutAnimation);

        _front = NewCanvas();
        _back = NewCanvas();
        _back.IsVisible = false;
        _media = new ShowMediaStage(options.Media, _front.BoundsOf, _front.ElementAt);
        _media.TriggersOthers = media => !_withoutAnimation && _controller.TriggersPassOver(media.Id);
        _media.Changed += (_, _) => _front.InvalidateVisual();
        _front.SizeChanged += (_, _) => _media.Relayout();
        _steps = new ShowStepPlayer(_controller, _animator, _media, visuals =>
        {
            Look(visuals);
            _front.InvalidateVisual();
        }, FreezeFront, Settle);
        _media.Measured += (_, length) => _steps.Learn(length);

        _stage = new Panel
        {
            Background = Brushes.Black,
            Children = { _back, _front, _media.Layer, _curtain, _pointer.Ink, _announcer.Region, _pointer.LaserLayer },
        };
        _front.ZIndex = 1;

        if (_rehearse) _stage.Children.Add(_rehearsal.Overlay);
        if (!_kiosk && options.Texts is { } texts) _stage.Children.Add(_controls = new ShowControls(this, _pointer, texts));

        Title = "PulseOffice — Deck";
        Background = Brushes.Black;
        _placement.Prepare(this);
        Content = _messages?.Over(_stage) ?? _stage;
        _messages?.Open(() => IsActive);

        ShowSlide(_front, _controller.SlideIndex);
        PlayEntry();

        if (_rehearse) _rehearsal.Start(_controller.Current?.Id);
        _loopClock.Touch(() => Restart(_controller.SlideIndex));

        Focusable = true;
        KeyDown += OnKeyDown;
        PointerPressed += OnPointerPressed;
        PointerMoved += OnPointerMoved;
        PointerWheelChanged += OnPointerWheelChanged;
        PointerReleased += (_, _) => _pointer.Release();
        Opened += (_, _) => { _placement.Place(this); Activate(); Focus(); };
    }

    private static Color ParseColor(string? hex) => !string.IsNullOrWhiteSpace(hex) && Color.TryParse(hex, out var color) ? color : Color.FromRgb(225, 29, 46);

    private readonly ShowSlideSetup _setup = new();

    private SlideView NewCanvas()
    {
        var canvas = new SlideView(_renderer)
        {
            Deck = _deck,
            Size = _deck.Size,
            DeckTheme = _deck.Theme,
            Master = _deck.Master,
            Padding = 0,
            ShowsPrompts = false,
            DesignMode = _forms is null,
            Forms = _forms,
            FieldEditor = _forms is null ? null : _fieldEditor,
        };
        canvas.ControlPressed += (_, pressed) =>
        {
            if (canvas.Slide is not { } slide || pressed.Element.Content is not PulseOffice.Document.Forms.FormControlObject form) return;
            _controlChanged?.Invoke(slide, pressed.Element with { Content = form with { Properties = pressed.Changed } });
            canvas.InvalidateVisual();
        };
        return canvas;
    }

    private void ShowSlide(SlideView canvas, int index)
    {
        var slide = index >= 0 && index < Playlist.Count ? Playlist[index] : null;
        _setup.Show(canvas, _deck, slide);
    }

    private bool Arrive()
    {
        if (_arrivedSlideIndex == _controller.SlideIndex) return false;
        _pointer.Arrive(_controller.SlideIndex);
        _arrivedSlideIndex = _controller.SlideIndex;
        _media.Enter(_controller.Current);
        _media.Arrive(_controller.Current?.Transition);
        _announcer.Slide(SlideNumber, SlideTotal);
        return true;
    }

    private void Look(Func<string, ElementVisual>? visuals)
    {
        _front.PlaybackVisual = Concealing(_front.Slide, visuals);
        VisualsChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? VisualsChanged;

    public Func<string, ElementVisual>? CurrentVisual => ReferenceEquals(_front.Slide, CurrentSlide) ? _front.PlaybackVisual : null;

    private Func<string, ElementVisual>? Concealing(Slide? slide, Func<string, ElementVisual>? visuals) =>
        slide?.Elements.Any(element => element is MediaElement { HideWhenStopped: true }) != true ? visuals
            : id => _media.Conceals(slide, id) ? ElementVisual.Absent : visuals?.Invoke(id) ?? ElementVisual.Shown;

    private void FreezeFront()
    {
        Settle();
        if (_rehearse) _rehearsal.Mark(_controller.Current?.Id);
        RestartAutoAdvance();
        SlideChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Settle()
    {
        if (_withoutAnimation)
        {
            Look(null);
            _front.InvalidateVisual();
        }
        else
        {
            var frozen = _controller.FrozenTimeMs();
            Look(frozen < 0 && _controller.Plan is not { NeedsVisuals: true } ? null : id => _controller.VisualAt(id, frozen));
            _front.InvalidateVisual();
            if (_controller.LoopsAt(frozen)) _animator.Loop(elapsed => { Look(id => _controller.VisualAt(id, frozen, loopElapsedMs: elapsed)); _front.InvalidateVisual(); });
        }
    }

    public ShowCurtain Screen => _keypad.Screen;

    private static int? Digit(Key key) => key switch
    {
        >= Key.D0 and <= Key.D9 => key - Key.D0,
        >= Key.NumPad0 and <= Key.NumPad9 => key - Key.NumPad0,
        _ => null,
    };

    private void RefreshScreen()
    {
        _curtain.IsVisible = _keypad.Screen != ShowCurtain.Slide;
        _curtain.Background = _keypad.Screen == ShowCurtain.White ? Brushes.White : Brushes.Black;
        _caption.Refresh(_keypad.Screen);
        _announcer.Screen(_keypad.Screen, SlideNumber, SlideTotal);
    }

    private void Resume()
    {
        _keypad.Resume();
        RefreshScreen();
    }

    private bool HandleScreenKey(Key key)
    {
        if (_keypad.Screen == ShowCurtain.End)
        {
            if (key is Key.Left or Key.Up or Key.PageUp or Key.Back) Resume();
            else Close();
            return true;
        }

        if (Digit(key) is { } digit)
        {
            _keypad.Type(digit);
            _announcer.Typed(_keypad.Typed);
            return true;
        }

        if (key == Key.Enter && _keypad.TakeNumber() is { } number)
        {
            Resume();
            if (number >= 1 && number <= _deck.Slides.Count)
            {
                var wanted = _deck.Slides[number - 1];
                GoToSlide(slide => ReferenceEquals(slide, wanted));
            }
            return true;
        }

        _keypad.ClearTyped();
        switch (key)
        {
            case Key.B or Key.OemPeriod:
                _keypad.Toggle(ShowCurtain.Black);
                RefreshScreen();
                return true;
            case Key.W or Key.OemComma:
                _keypad.Toggle(ShowCurtain.White);
                RefreshScreen();
                return true;
        }

        if (!_keypad.IsBlanked) return false;
        Resume();
        return true;
    }

    private bool Suspended => _messages is { IsBlocking: true };

    private void OnKeyDown(object? sender, KeyEventArgs e)
    {
        if (Suspended) return;
        PressKey(e.Key);
        e.Handled = true;
    }

    public void PressKey(Key key)
    {
        if (Suspended) return;
        if (!_loopClock.AllowsKey(key) || HandleScreenKey(key)) return;

        switch (key)
        {
            case Key.Escape:
                if (_pointer.Tool != ShowPointer.None) _pointer.Choose(_pointer.Tool);
                else Close();
                break;
            case Key.P:
                _pointer.Choose(ShowPointer.Pen);
                break;
            case Key.L:
                _pointer.Choose(ShowPointer.Laser);
                break;
            case Key.E:
                _pointer.Erase();
                break;
            case Key.Right or Key.Down or Key.Space or Key.Enter or Key.PageDown:
                Advance();
                break;
            case Key.Left or Key.Up or Key.PageUp or Key.Back:
                Back();
                break;
            case Key.Home:
                FirstExternal();
                break;
            case Key.End:
                LastExternal();
                break;
        }
    }

    public ShowPointer PointerTool => _pointer.Tool;

    public bool HasTypedNumber => _keypad.Typed.Length > 0;

    public PulseOffice.Platform.Media.MediaSession? CurrentSession =>
        CurrentMedia is [var first, ..] ? _media.SessionOf(first.Id) : null;

    void IShowSteering.Previous() => BackExternal();

    void IShowSteering.Next() => AdvanceExternal();

    void IShowSteering.Show(Slide slide)
    {
        if (!Suspended) GoToSlide(candidate => ReferenceEquals(candidate, slide));
    }

    void IShowSteering.ToggleBlack()
    {
        _keypad.Toggle(ShowCurtain.Black);
        RefreshScreen();
    }

    void IShowSteering.End() => Close();

    IReadOnlyList<Slide> IShowSteering.Slides => Playlist;

    Slide? IShowSteering.Shown => CurrentSlide;

    bool IShowSteering.Blank => _keypad.IsBlanked;

    public void AdvanceExternal()
    {
        if (!Suspended) Advance();
    }

    public void BackExternal()
    {
        if (!Suspended) Back();
    }

    public int SlidePosition => _controller.SlideIndex;

    public int SlideCount => Playlist.Count;

    public void FirstExternal()
    {
        if (Suspended) return;
        _controller.GoTo(0);
        _controller.Back();
        Jump();
    }

    public void LastExternal()
    {
        if (Suspended) return;
        _controller.GoTo(Playlist.Count - 1);
        Jump();
    }

    private void Advance()
    {
        if (_loopClock.SkipPause()) return;
        if (_keypad.Screen == ShowCurtain.End)
        {
            Close();
            return;
        }

        if (_keypad.IsBlanked)
        {
            Resume();
            return;
        }

        if (_animator.IsRunning)
        {
            _animator.Finish();
            return;
        }

        var slideBefore = _controller.SlideIndex;
        var result = _controller.Advance();

        switch (result)
        {
            case AdvanceResult.RevealedStep:
                _steps.PlayStep();
                break;
            case AdvanceResult.ChangedSlide:
                PlayTransition(slideBefore, _controller.SlideIndex);
                break;
            case AdvanceResult.Finished:
                if (_loop && Playlist.Count > 0) _loopClock.Loop(() => { _keypad.Pause(); RefreshScreen(); }, () => { _keypad.Resume(); Restart(_controller.SlideIndex); RefreshScreen(); }, seconds => _caption.Countdown(_keypad.Screen, seconds));
                else if (_rehearse) Close();
                else
                {
                    _media.Clear();
                    _keypad.End();
                    RefreshScreen();
                }
                break;
        }
    }

    private void Restart(int last)
    {
        _media.Clear();
        _arrivedSlideIndex = -1;
        _controller.GoTo(0);
        _controller.Back();
        if (last == 0) Jump();
        else PlayTransition(last, 0);
    }

    private void Back()
    {
        if (_keypad.Screen != ShowCurtain.Slide)
        {
            Resume();
            return;
        }

        if (_animator.IsRunning)
        {
            _animator.Finish();
            return;
        }

        var result = _controller.Back();
        if (result == AdvanceResult.None) return;
        if (result == AdvanceResult.RevealedStep)
            foreach (var undone in _controller.MediaNotStartedAt(_controller.FrozenTimeMs())) _media.Stop(undone);
        Jump();
    }

    private void OnPointerWheelChanged(object? sender, PointerWheelEventArgs e)
    {
        if (Suspended) return;
        Move(_gestures.ForWheel(e.Delta.Y));
        e.Handled = true;
    }

    private void Move(ShowMove move)
    {
        if (move == ShowMove.Forward) Advance();
        else if (move == ShowMove.Backward) Back();
    }

    private void OnPointerPressed(object? sender, Avalonia.Input.PointerPressedEventArgs e)
    {
        if (Suspended || e.Handled) return;
        var move = _gestures.ForPress(e.GetCurrentPoint(this).Properties.PointerUpdateKind);
        _loopClock.Touch(() => Restart(_controller.SlideIndex));
        if (move == ShowMove.Menu)
        {
            _controls?.OpenMenu(_stage);
            e.Handled = true;
            return;
        }

        if (_keypad.Screen != ShowCurtain.Slide)
        {
            Move(move);
            e.Handled = true;
            return;
        }

        if (move != ShowMove.Forward)
        {
            e.Handled = true;
            return;
        }

        if (_pointer.Press(e.GetPosition(_stage)))
        {
            e.Handled = true;
            return;
        }

        if (_animator.IsRunning) return;

        var point = e.GetPosition(_front);
        var element = _front.ElementAt(point);

        if (element is ObjectElement { Content: PulseOffice.Drawing.Assets.RasterImageObject { Map.IsEmpty: false } image }
            && MapTarget(image, _front.BoundsOf(element), point) is { } mapped && Follow(mapped))
        {
            e.Handled = true;
            return;
        }

        if (element is not null && _media.Conceals(_controller.Current, element.Id)) element = null;

        if (element is not null && Activate(element))
        {
            e.Handled = true;
            return;
        }

        if (element is not null && _controller.Current?.Interaction(element.Id) is { } action && Follow(action))
        {
            e.Handled = true;
            return;
        }

        if (_rehearse || _controller.ClickAdvances(_manualAdvance, _kiosk)) Advance();
        e.Handled = true;
    }

    public bool ActivateExternal(SlideElement? element)
    {
        if (Suspended || _animator.IsRunning || element is null || _keypad.Screen != ShowCurtain.Slide) return false;
        if (_controller.Current?.Find(element.Id) is not { } shown || _media.Conceals(_controller.Current, shown.Id)) return false;
        _loopClock.Touch(() => Restart(_controller.SlideIndex));
        return Activate(shown);
    }

    public IReadOnlyList<MediaElement> CurrentMedia =>
        _controller.Current is { } slide ? [.. slide.Elements.OfType<MediaElement>().Where(media => _media.Handles(media) && !_media.Conceals(slide, media.Id))] : [];

    private bool Activate(SlideElement element)
    {
        if (element is MediaElement media && _media.Handles(media))
        {
            var toggles = _withoutAnimation || _media.IsShown(media.Id) && !_controller.TriggersPassOver(media.Id) || !_controller.TriggersItself(media.Id);
            if (toggles) _ = _media.ActivateAsync(media);
            if (!_withoutAnimation && (!toggles || _controller.TriggersPassOver(media.Id)) && _controller.Trigger(media.Id) is { } cued)
                _steps.PlayTrigger(media.Id, cued);
            return true;
        }

        if (!_withoutAnimation && !_animator.IsRunning && _controller.Trigger(element.Id) is { } triggered)
        {
            _steps.PlayTrigger(element.Id, triggered);
            return true;
        }
        return false;
    }

    private void OnPointerMoved(object? sender, PointerEventArgs e)
    {
        if (Suspended) return;
        _loopClock.Touch(() => Restart(_controller.SlideIndex));
        _controls?.Reveal();
        if (_pointer.Move(e.GetPosition(_stage), e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)) return;

        ShowLinkTip(e.GetPosition(_front));
    }

    private void ShowLinkTip(Point point)
    {
        if (_linkTips is not { } tips) return;
        tips.Show(this, _pointer.Tool == ShowPointer.Laser || _animator.IsRunning ? null : _deckLinkTips?.At(_front, point));
    }

    private InteractiveAction? MapTarget(PulseOffice.Drawing.Assets.RasterImageObject image, Rect bounds, Point point)
    {
        if (bounds.Width <= 0 || bounds.Height <= 0) return null;
        if (image.Map.At((point.X - bounds.X) / bounds.Width, (point.Y - bounds.Y) / bounds.Height) is not { Target.Length: > 0 } area) return null;

        if (!area.Target.StartsWith('#'))
            return new InteractiveAction { TargetId = image.Id, Kind = InteractionKind.Hyperlink, Reference = area.Target };

        var name = area.Target[1..];
        var slide = _deck.Slides.FirstOrDefault(candidate => candidate.Id == name || candidate.Name == name);
        return slide is null ? null : new InteractiveAction { TargetId = image.Id, Kind = InteractionKind.GoToSlide, Reference = slide.Id };
    }

    private bool Follow(InteractiveAction action)
    {
        if (action.Kind != InteractionKind.PlaySound) _media.PlaySound(action.SoundPath, loop: false);
        var current = _controller.SlideIndex;
        switch (action.Kind)
        {
            case InteractionKind.NextSlide: return GoToSlideIndex(current + 1);
            case InteractionKind.PreviousSlide: return GoToSlideIndex(current - 1);
            case InteractionKind.FirstSlide: return GoToSlideIndex(0);
            case InteractionKind.LastSlide: return GoToSlideIndex(Playlist.Count - 1);
            case InteractionKind.GoToSlide:
                return GoToSlide(slide => slide.Id == action.Reference);
            case InteractionKind.StopShow:
                Close();
                return true;
            case InteractionKind.PlaySound:
                return _media.PlaySound(action.SoundPath, loop: false);
            case InteractionKind.RunMacro when action.Reference is { Length: > 0 } macro && _runMacro is { } run:
                _ = _messages?.WhileAsync(() => run(macro)) ?? run(macro);
                return true;
            case InteractionKind.Hyperlink:
                if (action.Reference is { Length: > 1 } local && local[0] == '#')
                {
                    var name = local[1..];
                    return GoToSlide(slide => slide.Id == name || slide.Name == name);
                }
                if (action.Reference is { Length: > 0 } url && Uri.TryCreate(url, UriKind.Absolute, out var uri)
                    && uri.Scheme is "http" or "https" or "mailto")
                    _ = LaunchAsync(url, uri);
                else _linkFailed?.Invoke(action.Reference ?? string.Empty, false);
                return true;
            default:
                return false;
        }
    }

    private async Task LaunchAsync(string address, Uri uri)
    {
        bool opened;
        try
        {
            opened = await Launcher.LaunchUriAsync(uri).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            opened = false;
        }

        if (!opened) _linkFailed?.Invoke(address, true);
    }

    private bool GoToSlide(Func<Slide, bool> wanted)
    {
        if ((Playlist.FirstOrDefault(wanted) ?? _deck.Slides.FirstOrDefault(wanted)) is not { } slide) return false;
        var index = _controller.Admit(slide, _playlists.DetourPosition(_deck, Playlist, slide));
        return GoToSlideIndex(index);
    }

    private bool GoToSlideIndex(int target)
    {
        if (target < 0 || target >= Playlist.Count) return false;
        if (target == _controller.SlideIndex) return true;

        var before = _controller.SlideIndex;
        _controller.GoTo(target);
        PlayTransition(before, target);
        return true;
    }

    private void Jump()
    {
        _keypad.Resume();
        RefreshScreen();
        _animator.Stop();
        ResetBack();
        ShowSlide(_front, _controller.SlideIndex);
        var cues = Arrive() ? _controller.EntryCues() : ShowCueTrack.Empty;
        FreezeFront();
        _media.Perform(cues.Rest());
    }

    private void PlayTransition(int fromIndex, int toIndex)
    {
        _media.Enter(Playlist[toIndex]);
        var transition = Playlist[toIndex].Transition;
        if (transition.IsNone)
        {
            ShowSlide(_front, toIndex);
            PlayEntry();
            return;
        }

        ShowSlide(_back, toIndex);
        _back.PlaybackVisual = InitialVisualFor(toIndex);
        _back.IsVisible = true;

        var effect = _transitions.EffectFor(transition);
        var dur = Math.Max(120, transition.DurationMs);
        var morph = _transitions.PlanMorph(transition, fromIndex >= 0 && fromIndex < Playlist.Count ? Playlist[fromIndex] : null, Playlist[toIndex]);
        var entering = _back.PlaybackVisual;
        var leaving = _front.PlaybackVisual;

        _animator.Run(dur, progress =>
        {
            if (morph is not null)
            {
                (_front.PlaybackVisual, _back.PlaybackVisual) = _transitions.MorphVisuals(morph, progress, leaving, entering);
                _front.InvalidateVisual();
                _back.InvalidateVisual();
            }
            var frame = effect.At(progress);
            _transitions.Apply(_back, frame.Incoming, Bounds.Size);
            _transitions.Apply(_front, frame.Outgoing, Bounds.Size);
            _back.ZIndex = frame.OutgoingOnTop ? 0 : 1;
            _front.ZIndex = frame.OutgoingOnTop ? 1 : 0;
        },
        () =>
        {
            ShowSlide(_front, toIndex);
            ResetBack();
            PlayEntry();
        });
    }

    private void ResetBack()
    {
        _back.IsVisible = false;
        _transitions.Reset(_back);
        _transitions.Reset(_front);
        _back.ZIndex = 0;
        _front.ZIndex = 1;
        _back.PlaybackVisual = null;
    }

    private void PlayEntry()
    {
        Arrive();
        if (_withoutAnimation || _controller.EntryWindow() is not { } window)
        {
            FreezeFront();
            _media.Perform(_controller.EntryCues().Rest());
            return;
        }

        Look(id => _controller.VisualAt(id, window.StartMs));
        _front.InvalidateVisual();
        _steps.PlayWindow(window);
    }

    private Func<string, ElementVisual>? InitialVisualFor(int index)
    {
        var plan = _controller.PlanOf(Playlist[index]);
        return Concealing(plan.Slide, plan.NeedsVisuals ? id => plan.VisualAt(id, -1, _ => -1) : null);
    }

    private void RestartAutoAdvance()
    {
        _autoAdvance?.Stop();
        _autoAdvance = null;

        if (_rehearse || _manualAdvance) return;

        if (_controller.StepIndex >= _controller.CurrentStepCount() - 1
            && _controller.Current?.Transition is { AdvancesAfterTime: true } t
            && t.AdvanceAfterMs > 0)
        {
            _autoAdvance = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(t.AdvanceAfterMs) };
            _autoAdvance.Tick += (_, _) =>
            {
                if (_animator.IsRunning || Suspended) return;
                _autoAdvance?.Stop();
                Advance();
            };
            _autoAdvance.Start();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        _messages?.Close();
        _animator.Stop();
        _media.Clear();
        _media.StopSound();
        _autoAdvance?.Stop();
        _loopClock.Stop();

        if (_rehearse) RehearsalFinished?.Invoke(this, _rehearsal.Finish());

        base.OnClosed(e);
    }
}
