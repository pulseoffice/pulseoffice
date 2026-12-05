using Avalonia;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class ShowMediaStageStackingTests
{
    private static readonly MediaElement Video = new() { Id = "video", Kind = MediaKind.Video, Data = [0], MimeType = "video/mp4" };
    private static readonly MediaElement Sound = new() { Id = "sound", Kind = MediaKind.Audio, Data = [0], MimeType = "audio/wav" };

    [Fact]
    public void A_playing_video_yields_presses_to_an_element_stacked_above_it()
    {
        var stage = new ShowMediaStage(null, _ => default, point => point.X < 10 ? Sound : Video);

        Assert.True(stage.Yields(Video, new Point(5, 5)));
        Assert.False(stage.Yields(Video, new Point(50, 5)));
    }
}
