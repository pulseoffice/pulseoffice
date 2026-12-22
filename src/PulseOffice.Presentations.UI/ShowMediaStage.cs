using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using PulseOffice.Localization;
using PulseOffice.Platform.Media;
using PulseOffice.Presentations;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

public sealed record ShowMediaOptions(
    Func<MediaElement, Task<MediaSession?>> Open,
    Func<MediaElement, Task> Fallback,
    ITextCatalog Texts,
    Func<string, bool, Task<MediaSession?>>? OpenSound = null,
    Action<MediaElement, Exception>? Failed = null);

public sealed record ShowMediaLength(Slide Slide, string MediaId, int LengthMs);

public sealed class ShowMediaStage
{
    private readonly ShowMediaOptions? _options;
    private readonly Func<SlideElement, Rect> _bounds;
    private readonly Func<Point, SlideElement?>? _elementAt;
    private readonly Dictionary<(Slide? Slide, string Id), ShownMedium> _shown = [];
    private readonly HashSet<(Slide? Slide, string Id)> _handedOver = [];
    private readonly ITransitionSoundCues _cues;
    private SlideTransition? _left;
    private Slide? _slide;
    private int _soundGeneration;
    private MediaSession? _sound;

    private sealed class ShownMedium(Slide? slide, MediaElement element)
    {
        public Slide? Slide => slide;

        public MediaElement Element => element;

        public MediaView? View { get; set; }

        public bool Wanted { get; set; } = true;

        public bool Dropped { get; set; }

        public int SlidesPassed { get; set; }
    }

    public ShowMediaStage(ShowMediaOptions? options, Func<SlideElement, Rect> bounds, Func<Point, SlideElement?>? elementAt = null)
        : this(options, bounds, new TransitionSoundCues(), elementAt)
    {
    }

    public ShowMediaStage(ShowMediaOptions? options, Func<SlideElement, Rect> bounds, ITransitionSoundCues cues, Func<Point, SlideElement?>? elementAt = null)
    {
        _elementAt = elementAt;
        ArgumentNullException.ThrowIfNull(cues);
        _cues = cues;
        ArgumentNullException.ThrowIfNull(bounds);
        _options = options;
        _bounds = bounds;
        Layer = new Canvas { ZIndex = 4 };
        Layer.SizeChanged += (_, _) => Relayout();
    }

    public Canvas Layer { get; }

    public event EventHandler? Changed;

    public event EventHandler<ShowMediaLength>? Measured;

    public Func<MediaElement, bool>? TriggersOthers { get; set; }

    public bool Handles(SlideElement? element) => element is MediaElement && _options is not null;

    public PulseOffice.Platform.Media.MediaSession? SessionOf(string mediaId) =>
        _shown.TryGetValue((_slide, mediaId), out var medium) ? medium.View?.Session : null;

    public bool IsShown(string mediaId) => _shown.ContainsKey((_slide, mediaId));

    public bool Conceals(Slide? slide, string elementId) =>
        _options is not null && slide?.Find(elementId) is MediaElement { HideWhenStopped: true } && !_shown.ContainsKey((slide, elementId));

    public Task ActivateAsync(MediaElement media)
    {
        ArgumentNullException.ThrowIfNull(media);
        return ToggleAsync(media, chosenByHand: true);
    }

    public void Enter(Slide? slide)
    {
        if (ReferenceEquals(slide, _slide)) return;
        _slide = slide;
        foreach (var medium in _shown.Values.ToList())
        {
            if (++medium.SlidesPassed >= medium.Element.StopAfterSlides) Drop(medium);
            else if (medium.View is { } view) view.IsVisible = ReferenceEquals(medium.Slide, slide);
        }
    }

    public void Perform(IEnumerable<AnimationEffect> effects)
    {
        ArgumentNullException.ThrowIfNull(effects);
        if (_options is null) return;
        foreach (var effect in effects)
        {
            if (_slide?.Find(effect.TargetId) is not MediaElement { Hidden: false } media) continue;
            switch (effect.Preset)
            {
                case MediaPresets.Play: _ = PlayAsync(media); break;
                case MediaPresets.TogglePause: _ = ToggleAsync(media, chosenByHand: false); break;
                case MediaPresets.Stop: Stop(media.Id); break;
            }
        }
    }

    public void Stop(string mediaId)
    {
        if (_shown.TryGetValue((_slide, mediaId), out var medium)) Drop(medium);
    }

    private Task PlayAsync(MediaElement media)
    {
        if (!_shown.TryGetValue((_slide, media.Id), out var medium)) return OpenAsync(media, chosenByHand: false);
        medium.Wanted = true;
        if (medium.View is { Session.IsPlaying: false } view) view.Session.Start();
        return Task.CompletedTask;
    }

    private Task ToggleAsync(MediaElement media, bool chosenByHand)
    {
        if (!_shown.TryGetValue((_slide, media.Id), out var medium)) return OpenAsync(media, chosenByHand);
        if (medium.View is { } view) view.Session.Toggle();
        else medium.Wanted = !medium.Wanted;
        return Task.CompletedTask;
    }

    private async Task OpenAsync(MediaElement media, bool chosenByHand)
    {
        if (_options is not { } options) return;
        var medium = new ShownMedium(_slide, media);
        var key = (_slide, media.Id);
        if (!chosenByHand && _handedOver.Contains(key)) return;
        _shown[key] = medium;

        var session = await Opened(options, media).ConfigureAwait(true);
        if (medium.Slide is { } slide)
            Measured?.Invoke(this, new ShowMediaLength(slide, media.Id, (int)Math.Clamp(session?.Window.Length.TotalMilliseconds ?? 1, 1, AnimationEffect.LongestTimingMs)));
        if (medium.Dropped)
        {
            session?.Dispose();
            return;
        }

        if (session is null)
        {
            _shown.Remove(key);
            _handedOver.Add(key);
            if (medium.Wanted) await FallBack(options, media).ConfigureAwait(true);
            return;
        }

        var view = new MediaView(session, options.Texts, media.Kind == MediaKind.Video && session.Playback.Info is { HasVideo: true })
        {
            IsVisible = ReferenceEquals(medium.Slide, _slide),
        };
        view.PassesPress = press => Yields(media, press.GetPosition(Layer)) || TriggersOthers?.Invoke(media) == true;
        medium.View = view;
        Layer.Children.Add(view);
        Place(media, view);
        if (media.HideWhenStopped || media.RewindWhenFinished || media.PlaysFullScreen)
            session.Finished += (_, _) => OnInterfaceThread(() => Drop(medium));
        if (medium.Wanted) session.Start();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private static void OnInterfaceThread(Action run)
    {
        if (Dispatcher.UIThread.CheckAccess()) run();
        else Dispatcher.UIThread.Post(run);
    }

    private static async Task<MediaSession?> Opened(ShowMediaOptions options, MediaElement media)
    {
        try
        {
            return await options.Open(media).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return null;
        }
    }

    private static async Task FallBack(ShowMediaOptions options, MediaElement media)
    {
        try
        {
            await options.Fallback(media).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            options.Failed?.Invoke(media, ex);
        }
    }

    public bool PlaySound(string? path, bool loop)
    {
        if (string.IsNullOrEmpty(path) || _options?.OpenSound is not { } open) return false;
        StopSound();
        _ = StartSoundAsync(open, path, loop, _soundGeneration);
        return true;
    }

    public void Arrive(SlideTransition? arriving)
    {
        var cue = _cues.Arriving(_left, arriving);
        _left = arriving;
        if (cue.Action == TransitionSoundAction.Play) PlaySound(cue.Path, cue.Loop);
        else if (cue.Action == TransitionSoundAction.Stop) StopSound();
    }

    public void StopSound()
    {
        _soundGeneration++;
        _sound?.Dispose();
        _sound = null;
    }

    private async Task StartSoundAsync(Func<string, bool, Task<MediaSession?>> open, string path, bool loop, int generation)
    {
        MediaSession? session;
        try
        {
            session = await open(path, loop).ConfigureAwait(true);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            return;
        }

        if (session is null) return;
        if (generation != _soundGeneration)
        {
            session.Dispose();
            return;
        }

        _sound = session;
        session.Start();
    }

    public bool Yields(MediaElement media, Point point) =>
        _elementAt?.Invoke(point) is { } top && !string.Equals(top.Id, media.Id, StringComparison.Ordinal);

    public void Relayout()
    {
        foreach (var medium in _shown.Values)
            if (medium.View is { } view) Place(medium.Element, view);
    }

    public void Clear()
    {
        foreach (var medium in _shown.Values.ToList()) Drop(medium);
    }

    private void Drop(ShownMedium medium)
    {
        if (medium.Dropped) return;
        medium.Dropped = true;
        _shown.Remove((medium.Slide, medium.Element.Id));
        if (medium.View is { } view)
        {
            Layer.Children.Remove(view);
            view.Dispose();
        }

        Changed?.Invoke(this, EventArgs.Empty);
    }

    private void Place(MediaElement element, MediaView view)
    {
        var bounds = element.PlaysFullScreen ? new Rect(Layer.Bounds.Size) : _bounds(element);
        Canvas.SetLeft(view, bounds.X);
        Canvas.SetTop(view, bounds.Y);
        view.Width = Math.Max(1, bounds.Width);
        view.Height = Math.Max(1, bounds.Height);
        view.ZIndex = element.PlaysFullScreen ? 1 : 0;
    }
}
