using PulseOffice.Platform;
using PulseOffice.Platform.Mac;
using PulseOffice.Platform.Windows;

namespace PulseOffice.Desktop.Composition;

public sealed class VideoEncoderProvider(IPlatformChoice platform, IExecutableLocator executables, IExternalProcess processes) : IVideoEncoderProvider
{
    private readonly Lazy<IVideoEncoder> _encoder = new(() => platform.Pick<IVideoEncoder>(
        () => new VideoToolboxVideoEncoder(),
        () => new MediaFoundationVideoEncoder(),
        () => Ffmpeg(executables, processes)));

    public IVideoEncoder Current => _encoder.Value;

    private static IVideoEncoder Ffmpeg(IExecutableLocator executables, IExternalProcess processes)
    {
        var ffmpeg = new FfmpegVideoEncoder(executables, new FfmpegEncoderChoice(processes));
        return ffmpeg.IsAvailable ? ffmpeg : new UnavailableVideoEncoder("ffmpeg");
    }
}
