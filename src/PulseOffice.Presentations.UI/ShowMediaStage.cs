using Avalonia;
using Avalonia.Controls;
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

public sealed class ShowMediaStage
{
    private readonly ShowMediaOptions? _options;
    private readonly Func<SlideElement, Rect> _bounds;
    private readonly Func<Point, SlideElement?>? _elementAt;
    private readonly Dictionary<string, (MediaElement Element, MediaView View)> _playing = new(StringComparer.Ordinal);
    private readonly MediaAutoPlay _autoPlay = new();
    private readonly ITransitionSoundCues _cues;
    private SlideTransition? _left;
    private int _generation;
    private int _soundGeneration;
    private MediaSession? _sound;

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
    }

    public Canvas Layer { get; }

    public bool Handles(SlideElement? element) => element is MediaElement && _options is not null;

    public Task ActivateAsync(MediaElement media) => StartAsync(media, fallback: true);

    public void StartAutomatic(Slide? slide)
    {
        if (slide is null || _options is null) return;
        foreach (var media in _autoPlay.Starting(slide))
            if (!_playing.ContainsKey(media.Id)) _ = StartAsync(media, fallback: false);
    }

    private async Task StartAsync(MediaElement media, bool fallback)
    {
        ArgumentNullException.ThrowIfNull(media);
        if (_options is not { } options) return;
        if (_playing.TryGetValue(media.Id, out var current))
        {
            current.View.Session.Toggle();
            return;
        }

        var generation = _generation;
        var session = await Opened(options, media).ConfigureAwait(true);
        if (session is null)
        {
            if (fallback) await FallBack(options, media).ConfigureAwait(true);
            return;
        }

        if (generation != _generation || _playing.ContainsKey(media.Id))
        {
            session.Dispose();
            return;
        }

        var view = new MediaView(session, options.Texts, media.Kind == MediaKind.Video && session.Playback.Info is { HasVideo: true });
        view.PassesPress = press => Yields(media, press.GetPosition(Layer));
        _playing[media.Id] = (media, view);
        Layer.Children.Add(view);
        Place(media, view);
        session.Start();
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
        foreach (var (element, view) in _playing.Values) Place(element, view);
    }

    public void Clear()
    {
        _generation++;
        foreach (var (_, view) in _playing.Values) view.Dispose();
        _playing.Clear();
        Layer.Children.Clear();
    }

    private void Place(MediaElement element, MediaView view)
    {
        var bounds = _bounds(element);
        Canvas.SetLeft(view, bounds.X);
        Canvas.SetTop(view, bounds.Y);
        view.Width = Math.Max(1, bounds.Width);
        view.Height = Math.Max(1, bounds.Height);
    }
}
