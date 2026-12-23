using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Platform.Media;

namespace PulseOffice.Desktop.Composition;

public sealed class MediaPlaybackProvider(
    IPlatformChoice platform,
    IExecutableLocator executables,
    IExternalProcess processes,
    ITemporaryFiles temporary,
    ILogger<DecodedMediaPlayback> logger) : IMediaPlaybackFactory
{
    private readonly Lazy<IMediaPlaybackFactory> _chosen = new(() => platform.Pick(
        () => Choose(MacDecoder(executables, processes), new AudioQueueOutputFactory(), temporary, logger),
        () => Choose(new MediaFoundationMediaDecoder(), new WaveOutAudioOutputFactory(), temporary, logger),
        () => Choose(new FfmpegMediaDecoder(executables, processes), new ProcessAudioOutputFactory(executables), temporary, logger)));

    public bool IsAvailable => _chosen.Value.IsAvailable;

    public IMediaPlayback Create() => _chosen.Value.Create();

    private static IMediaDecoder MacDecoder(IExecutableLocator executables, IExternalProcess processes)
    {
        var native = new AvFoundationMediaDecoder();
        return native.IsAvailable ? native : new FfmpegMediaDecoder(executables, processes);
    }

    private static IMediaPlaybackFactory Choose(IMediaDecoder decoder, IAudioOutputFactory audio, ITemporaryFiles temporary, ILogger<DecodedMediaPlayback> logger) =>
        decoder.IsAvailable
            ? new DecodedMediaPlaybackFactory(decoder, audio, temporary, logger)
            : new UnavailableMediaPlaybackFactory();
}
