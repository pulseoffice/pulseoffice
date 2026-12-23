using Microsoft.Extensions.Logging.Abstractions;
using PulseOffice.Foundation.Network;
using PulseOffice.Platform;
using PulseOffice.Platform.Media;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class WindowsMediaFailureTests : IDisposable
{
    private readonly string _root = Path.Combine(PulseOffice.Testing.TestTemp.Root, $"pulse-media-tests-{Guid.NewGuid():N}");
    private readonly TemporaryFiles _temporary;

    public WindowsMediaFailureTests() => _temporary = new TemporaryFiles(_root);

    public void Dispose()
    {
        _temporary.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed class ThrowingDecoder : IMediaDecoder
    {
        public bool IsAvailable => true;
        public Task<MediaInfo?> ProbeAsync(string path, CancellationToken ct = default) => throw new InvalidCastException("variant");
        public IMediaAudioStream? OpenAudio(string path, TimeSpan start, PcmFormat format) => null;
        public IMediaVideoStream? OpenVideo(string path, MediaInfo info, TimeSpan start) => null;
    }

    private sealed class NoAudio : IAudioOutputFactory
    {
        public bool IsAvailable => false;
        public IAudioOutput? Open(PcmFormat format) => null;
    }

    private sealed class RecordingFactory(Func<IMediaPlayback> create) : IMediaPlaybackFactory
    {
        public List<MediaSource> Opened { get; } = [];
        public bool IsAvailable => true;
        public IMediaPlayback Create() => new Recording(create(), Opened);
    }

    private sealed class Recording(IMediaPlayback inner, List<MediaSource> opened) : IMediaPlayback
    {
        public MediaInfo? Info => inner.Info;
        public TimeSpan Duration => inner.Duration;
        public TimeSpan Position => inner.Position;
        public bool IsPlaying => inner.IsPlaying;
        public double Volume { get => inner.Volume; set => inner.Volume = value; }
        public bool Disposed { get; private set; }
        public event EventHandler<TimeSpan>? PositionChanged { add => inner.PositionChanged += value; remove => inner.PositionChanged -= value; }
        public event EventHandler? Ended { add => inner.Ended += value; remove => inner.Ended -= value; }
        public event EventHandler<MediaFrame>? FrameReady { add => inner.FrameReady += value; remove => inner.FrameReady -= value; }

        public Task<bool> OpenAsync(MediaSource source, CancellationToken ct = default)
        {
            opened.Add(source);
            return inner.OpenAsync(source, ct);
        }

        public void Play() => inner.Play();
        public void Pause() => inner.Pause();
        public void Stop() => inner.Stop();
        public void Seek(TimeSpan position) => inner.Seek(position);

        public void Dispose()
        {
            Disposed = true;
            inner.Dispose();
        }
    }

    private DecodedMediaPlayback Decoded() => new(new ThrowingDecoder(), new NoAudio(), _temporary, NullLogger.Instance);

    private ShowMediaSessions Sessions(IMediaPlaybackFactory factory) =>
        new(new DeckMediaFiles(new ExecutableFileTypes(), new NetworkSharePaths()), factory, new MediaVolumeCurve(),
            _temporary, NullLogger<ShowMediaSessions>.Instance);

    private static MediaElement Video() => new() { Id = "v", Kind = MediaKind.Video, Data = [0, 0, 0, 1], MimeType = "video/mp4" };

    private int SpilledFiles() => Directory.Exists(_root) ? Directory.EnumerateFiles(_root, "*", SearchOption.AllDirectories).Count(path => Path.GetFileName(path) != "session.lock") : 0;

    [Fact]
    public void The_duration_attribute_is_read_from_the_unwrapped_value_in_hundred_nanoseconds()
    {
        var durations = new MediaDurationValue();

        Assert.Equal(TimeSpan.FromSeconds(3), durations.FromHundredNanoseconds(30_000_000UL));
        Assert.Equal(TimeSpan.FromSeconds(3), durations.FromHundredNanoseconds(30_000_000L));
        Assert.Equal(TimeSpan.Zero, durations.FromHundredNanoseconds(new object()));
        Assert.Equal(TimeSpan.Zero, durations.FromHundredNanoseconds(null));
        Assert.Equal(TimeSpan.Zero, durations.FromHundredNanoseconds(ulong.MaxValue));
    }

    [Fact]
    public async Task A_decoder_exception_is_a_failed_open_and_the_spilled_copy_goes_with_the_player()
    {
        var playback = Decoded();

        Assert.False(await playback.OpenAsync(new StreamMediaSource(new MemoryStream([1, 2, 3]), ".mp4"), TestContext.Current.CancellationToken));
        Assert.Equal(1, SpilledFiles());

        playback.Dispose();
        Assert.Equal(0, SpilledFiles());
    }

    [Fact]
    public async Task A_failing_backend_lets_the_show_fall_back_to_the_system_player()
    {
        var factory = new RecordingFactory(Decoded);
        var fallbacks = 0;
        var options = new ShowMediaOptions(
            media => Sessions(factory).OpenAsync(media, null),
            _ =>
            {
                fallbacks++;
                return Task.CompletedTask;
            },
            new PulseOffice.Localization.TextCatalog());
        var stage = new ShowMediaStage(options, _ => default);

        await stage.ActivateAsync(Video());

        Assert.Equal(1, fallbacks);
    }

    [Fact]
    public async Task An_exception_in_open_and_in_the_fallback_is_observed_and_reported()
    {
        var failures = new List<Exception>();
        var options = new ShowMediaOptions(
            _ => throw new InvalidCastException("open"),
            _ => throw new InvalidOperationException("fallback"),
            new PulseOffice.Localization.TextCatalog(),
            Failed: (_, ex) => failures.Add(ex));
        var stage = new ShowMediaStage(options, _ => default);

        await stage.ActivateAsync(Video());

        Assert.Equal("fallback", Assert.Single(failures).Message);
    }

    [Fact]
    public async Task Each_medium_is_copied_once_per_show_and_the_copies_go_when_the_show_ends()
    {
        var factory = new RecordingFactory(Decoded);
        var sessions = Sessions(factory);
        var media = Video();
        var copies = sessions.NewCopies();

        Assert.Null(await sessions.OpenAsync(media, null, copies));
        Assert.Null(await sessions.OpenAsync(media, null, copies));

        var paths = factory.Opened.Cast<FileMediaSource>().Select(source => source.Path).Distinct().ToList();
        Assert.Single(paths);
        Assert.Equal(1, copies.Count);
        Assert.Equal(1, SpilledFiles());

        copies.Dispose();
        Assert.Equal(0, SpilledFiles());
    }
}
