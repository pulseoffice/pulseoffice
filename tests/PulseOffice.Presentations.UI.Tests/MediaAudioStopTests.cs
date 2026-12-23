using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Platform.Media;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class MediaAudioStopTests : IDisposable
{
    private readonly string _root = Path.Combine(PulseOffice.Testing.TestTemp.Root, $"pulse-media-stop-{Guid.NewGuid():N}");
    private readonly TemporaryFiles _temporary;

    public MediaAudioStopTests() => _temporary = new TemporaryFiles(_root);

    public void Dispose()
    {
        _temporary.Dispose();
        if (Directory.Exists(_root)) Directory.Delete(_root, recursive: true);
    }

    private sealed class SilenceDecoder : IMediaDecoder
    {
        public bool IsAvailable => true;
        public Task<MediaInfo?> ProbeAsync(string path, CancellationToken ct = default) =>
            Task.FromResult<MediaInfo?>(new MediaInfo(TimeSpan.FromSeconds(10), true, false, 0, 0));
        public IMediaAudioStream? OpenAudio(string path, TimeSpan start, PcmFormat format) => new Silence();
        public IMediaVideoStream? OpenVideo(string path, MediaInfo info, TimeSpan start) => null;
    }

    private sealed class Silence : IMediaAudioStream
    {
        public int Read(Span<byte> pcm)
        {
            pcm.Clear();
            return pcm.Length;
        }

        public void Dispose()
        {
        }
    }

    private sealed class BlockingOutput : IAudioOutput
    {
        private readonly ManualResetEventSlim _disposed = new();
        public ManualResetEventSlim Writing { get; } = new();
        public TimeSpan Played => TimeSpan.Zero;

        public void Write(ReadOnlySpan<byte> pcm)
        {
            Writing.Set();
            _disposed.Wait();
            throw new ObjectDisposedException(nameof(BlockingOutput));
        }

        public void Dispose() => _disposed.Set();
    }

    private sealed class BlockingOutputs : IAudioOutputFactory
    {
        public BlockingOutput Last { get; private set; } = new();
        public bool IsAvailable => true;
        public IAudioOutput? Open(PcmFormat format) => Last = new BlockingOutput();
    }

    private sealed class RecordingLogger : ILogger
    {
        public ManualResetEventSlim Logged { get; } = new();
        public List<LogLevel> Levels { get; } = [];
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception, Func<TState, Exception?, string> formatter)
        {
            lock (Levels) Levels.Add(logLevel);
            Logged.Set();
        }
    }

    [Fact]
    public async Task Stopping_while_the_output_is_written_is_not_a_warning()
    {
        var file = Path.Combine(_temporary.NewFolder("audio-"), "a.wav");
        File.WriteAllBytes(file, [0]);
        var outputs = new BlockingOutputs();
        var logger = new RecordingLogger();
        using var playback = new DecodedMediaPlayback(new SilenceDecoder(), outputs, _temporary, logger);
        Assert.True(await playback.OpenAsync(new FileMediaSource(file), TestContext.Current.CancellationToken));

        playback.Play();
        Assert.True(outputs.Last.Writing.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        playback.Stop();

        Assert.True(logger.Logged.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken));
        lock (logger.Levels) Assert.DoesNotContain(LogLevel.Warning, logger.Levels);
    }
}
