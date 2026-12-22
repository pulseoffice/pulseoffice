using PulseOffice.Platform.Media;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round348MutedMediaTests
{
    private sealed class SilentPlayback : IMediaPlayback
    {
        public MediaInfo? Info => new(TimeSpan.FromSeconds(5), true, false, 0, 0);
        public TimeSpan Duration => TimeSpan.FromSeconds(5);
        public TimeSpan Position => TimeSpan.Zero;
        public bool IsPlaying => false;
        public double Volume { get; set; } = 1;
        public bool Silent { get; set; }

        public event EventHandler<TimeSpan>? PositionChanged { add { } remove { } }
        public event EventHandler? Ended { add { } remove { } }
        public event EventHandler<MediaFrame>? FrameReady { add { } remove { } }

        public Task<bool> OpenAsync(MediaSource source, CancellationToken ct = default) => Task.FromResult(true);
        public void Play() { }
        public void Pause() { }
        public void Stop() { }
        public void Seek(TimeSpan position) { }
        public void Dispose() { }
    }

    [Fact]
    public void A_muted_medium_opens_no_sound_and_unmuting_brings_it_back()
    {
        var playback = new SilentPlayback();
        var session = new MediaSession(playback, new MediaPlaybackSettings { Muted = true }, new MediaVolumeCurve());

        Assert.True(playback.Silent);
        session.Update(new MediaPlaybackSettings());
        Assert.False(playback.Silent);
    }
}
