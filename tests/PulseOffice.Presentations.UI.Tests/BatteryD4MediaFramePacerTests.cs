using PulseOffice.Platform.Media;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class BatteryD4MediaFramePacerTests
{
    private static TimeSpan Ms(int value) => TimeSpan.FromMilliseconds(value);

    [Fact]
    public void Frames_with_increasing_stamps_wait_for_the_clock()
    {
        var pacer = new MediaFramePacer(TimeSpan.Zero);
        Assert.Equal(Ms(0), pacer.Wait(Ms(0), Ms(0)));
        Assert.Equal(Ms(40), pacer.Wait(Ms(40), Ms(0)));
        Assert.Equal(Ms(30), pacer.Wait(Ms(80), Ms(50)));
    }

    [Fact]
    public void Frames_without_usable_stamps_are_spaced_by_the_last_interval()
    {
        var pacer = new MediaFramePacer(TimeSpan.Zero);
        pacer.Due(Ms(0));
        pacer.Due(Ms(40));
        Assert.Equal(Ms(80), pacer.Due(Ms(0)));
        Assert.Equal(Ms(120), pacer.Due(Ms(0)));
    }

    [Fact]
    public void Frames_all_stamped_zero_play_at_the_default_rate_from_the_start()
    {
        var pacer = new MediaFramePacer(Ms(2000));
        Assert.Equal(Ms(2000), pacer.Due(TimeSpan.Zero));
        Assert.Equal(Ms(2000) + MediaFramePacer.DefaultInterval, pacer.Due(TimeSpan.Zero));
    }
}

public sealed class BatteryD4MediaNameTests
{
    [Theory]
    [InlineData("1.1", "audio/wav", "1.1.wav")]
    [InlineData("clip.mp4", "video/mp4", "clip.mp4")]
    [InlineData("2.3", "application/x-unknown", "2.3")]
    public void Embedded_media_names_carry_the_extension_of_their_type(string name, string type, string expected) =>
        Assert.Equal(expected, PulseOffice.UI.Controls.Objects.MediaTypes.Named(name, type));
}
