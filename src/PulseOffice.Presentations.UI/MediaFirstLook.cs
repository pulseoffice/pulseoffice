using PulseOffice.Drawing.Assets.Filters;
using PulseOffice.Platform.Media;
using PulseOffice.Shell;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Presentations.UI;

public sealed record MediaLook(int Width, int Height, byte[]? Poster);

public interface IMediaFirstLook
{
    Task<MediaLook?> LookAsync(MediaElement media, Presentation? deck);
}

public sealed class MediaFirstLook(IShowMediaSessions sessions, IDocumentWorkspace workspace, IBitmapPixels pixels) : IMediaFirstLook
{
    private readonly TimeSpan _patience = TimeSpan.FromSeconds(3);

    public async Task<MediaLook?> LookAsync(MediaElement media, Presentation? deck)
    {
        ArgumentNullException.ThrowIfNull(media);
        if (media.Kind != MediaKind.Video) return null;
        var owner = deck is null ? workspace.Active : workspace.Documents.FirstOrDefault(document => ReferenceEquals(document.Model, deck));
        var opening = sessions.OpenAsync(media with { Muted = true }, owner?.Path);
        MediaSession? session;
        try
        {
            session = await opening.WaitAsync(_patience).ConfigureAwait(true);
        }
        catch (TimeoutException)
        {
            _ = opening.ContinueWith(late => late.Result?.Dispose(), CancellationToken.None, TaskContinuationOptions.OnlyOnRanToCompletion, TaskScheduler.Default);
            return null;
        }
        using (session)
        {
            if (session?.Playback.Info is not { HasVideo: true, Width: > 0, Height: > 0 } info) return null;
            return new MediaLook(info.Width, info.Height, await PosterAsync(session.Playback).ConfigureAwait(true));
        }
    }

    private async Task<byte[]?> PosterAsync(IMediaPlayback playback)
    {
        var first = new TaskCompletionSource<MediaFrame>(TaskCreationOptions.RunContinuationsAsynchronously);
        void Take(object? sender, MediaFrame frame) => first.TrySetResult(frame);
        playback.FrameReady += Take;
        try
        {
            playback.Volume = 0;
            playback.Play();
            var frame = await first.Task.WaitAsync(_patience).ConfigureAwait(true);
            return pixels.EncodePng(pixels.Create(new BgraImage([.. frame.Bgra], frame.Width, frame.Height)));
        }
        catch (TimeoutException)
        {
            return null;
        }
        finally
        {
            playback.FrameReady -= Take;
            playback.Stop();
        }
    }
}
