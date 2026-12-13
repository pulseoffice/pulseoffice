using PulseOffice.Platform;
using PulseOffice.Platform.Linux;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class WindowShadowExtentsTests
{
    [Theory]
    [InlineData(9, 1, 8)]
    [InlineData(9, 1.5, 12)]
    [InlineData(1, 2, 0)]
    [InlineData(0, 1, 0)]
    public void Only_the_invisible_margin_is_published(double margin, double scaling, int expected) =>
        Assert.Equal(new ShadowExtents(expected, expected, expected, expected), ShadowExtents.Around(margin, margin, margin, margin, scaling));

    [Fact]
    public void Only_linux_publishes_a_shadow_and_leaves_the_pointer_to_the_title_bar()
    {
        IWindowChrome linux = new LinuxWindowChrome();

        Assert.NotNull(linux.ShadowExtents);
        Assert.True(linux.MoveDragTakesPointer);
    }
}
