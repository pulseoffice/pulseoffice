using PulseOffice.Foundation.Review;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class StableAuthorColorsTests
{
    [Fact]
    public void An_author_keeps_its_colour_when_others_disappear()
    {
        var palette = new AuthorPalette();
        var first = palette.For(["Ada", "Bruno", "Chloe"]);

        var later = palette.For(["Chloe", "Bruno"]);

        Assert.Equal(first["Bruno"], later["Bruno"]);
        Assert.Equal(first["Chloe"], later["Chloe"]);
        Assert.NotEqual(later["Bruno"], later["Chloe"]);
    }
}
