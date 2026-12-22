using Xunit;

namespace PulseOffice.Charts.Tests;

public sealed class ChartPaletteTests
{
    [Fact]
    public void UnIndiceNegativoDaComunqueUnColoreDellaTavolozza()
    {
        var palette = new ChartPalette();
        Assert.Equal(palette.For(7), palette.For(-1));
        Assert.Equal(palette.For(0), palette.For(-8));
    }
}
