using PulseOffice.Drawing.Fontwork;
using Xunit;

namespace PulseOffice.Drawing.Tests;

public sealed class FontworkPathSpreadTests
{
    private readonly FontworkPath _path = new();

    [Fact]
    public void Short_text_on_a_circle_is_spread_around_the_whole_circle()
    {
        var placements = _path.Place(FontworkWarp.Circle, [0.05, 0.05, 0.05]);
        Assert.True(placements[0].X < 0.4, $"first {placements[0].X}");
        Assert.True(placements[1].X > 0.6, $"second {placements[1].X}");
    }

    [Fact]
    public void Short_text_on_a_wave_runs_from_one_end_to_the_other()
    {
        var placements = _path.Place(FontworkWarp.Wave, [0.05, 0.05]);
        Assert.True(placements[0].X < 0.35 && placements[1].X > 0.65, $"{placements[0].X} {placements[1].X}");
    }

    [Fact]
    public void Short_text_on_an_arch_stays_centred()
    {
        var placements = _path.Place(FontworkWarp.ArchUp, [0.05, 0.05]);
        Assert.InRange(placements[0].X, 0.3, 0.5);
        Assert.InRange(placements[1].X, 0.5, 0.7);
    }
}
