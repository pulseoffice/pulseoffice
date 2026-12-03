using Microsoft.Extensions.Logging;
using PulseOffice.Platform;
using PulseOffice.Platform.Media;
using PulseOffice.Presentations;

namespace PulseOffice.Presentations.UI;

public interface IShowMediaSessions
{
    Task<MediaSession?> OpenAsync(MediaElement media, string? documentPath, ShowMediaCopies? copies = null);

    Task<MediaSession?> OpenSoundAsync(EmbeddedSound sound, bool loop, ShowMediaCopies? copies = null);

    ShowMediaCopies NewCopies();
}

public sealed class ShowMediaSessions(
    IDeckMediaFiles mediaFiles,
    IMediaPlaybackFactory playback,
    MediaVolumeCurve curve,
    ITemporaryFiles temporary,
    ILogger<ShowMediaSessions> logger) : IShowMediaSessions
{
    private readonly MediaFileExtensions _extensions = new();

    public ShowMediaCopies NewCopies() => new(temporary, logger);

    public async Task<MediaSession?> OpenAsync(MediaElement media, string? documentPath, ShowMediaCopies? copies = null)
    {
        ArgumentNullException.ThrowIfNull(media);
        if (!playback.IsAvailable) return null;
        IMediaPlayback? player = null;
        try
        {
            if (Source(media, documentPath, copies) is not { } source) return null;
            player = playback.Create();
            if (await player.OpenAsync(source).ConfigureAwait(true)) return new MediaSession(player, Settings(media), curve);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Slide show medium could not be played in the app: {Reason}: {Message}", ex.GetType().Name, ex.Message);
        }

        player?.Dispose();
        return null;
    }

    public async Task<MediaSession?> OpenSoundAsync(EmbeddedSound sound, bool loop, ShowMediaCopies? copies = null)
    {
        ArgumentNullException.ThrowIfNull(sound);
        if (!playback.IsAvailable || sound.Data.Length == 0) return null;
        IMediaPlayback? player = null;
        try
        {
            var extension = Path.GetExtension(sound.Path) is { Length: > 1 } named ? named : _extensions.FromType(sound.MimeType);
            MediaSource source = copies is not null
                ? new FileMediaSource(copies.PathFor(sound.Data, extension))
                : new StreamMediaSource(new MemoryStream(sound.Data, writable: false), extension);
            player = playback.Create();
            if (await player.OpenAsync(source).ConfigureAwait(true))
                return new MediaSession(player, new MediaPlaybackSettings { Loop = loop }, curve);
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not OutOfMemoryException)
        {
            logger.LogWarning("Slide show sound could not be played: {Reason}: {Message}", ex.GetType().Name, ex.Message);
        }

        player?.Dispose();
        return null;
    }

    public MediaPlaybackSettings Settings(MediaElement media)
    {
        ArgumentNullException.ThrowIfNull(media);
        return new MediaPlaybackSettings
        {
            Loop = media.Loop,
            Volume = media.Volume,
            Muted = media.Muted,
            TrimStart = media.TrimStart,
            TrimEnd = media.TrimEnd,
            FadeIn = media.FadeIn,
            FadeOut = media.FadeOut,
        };
    }

    private MediaSource? Source(MediaElement media, string? documentPath, ShowMediaCopies? copies) => mediaFiles.Source(media, documentPath) switch
    {
        LinkedMediaFile { Exists: true } file => new FileMediaSource(file.Path),
        EmbeddedMediaSource when copies is not null => new FileMediaSource(copies.PathFor(media.Data, _extensions.For(media))),
        EmbeddedMediaSource => new StreamMediaSource(new MemoryStream(media.Data, writable: false), _extensions.For(media)),
        _ => null,
    };
}
