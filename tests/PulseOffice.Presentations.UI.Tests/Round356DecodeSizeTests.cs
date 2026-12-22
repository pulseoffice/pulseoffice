using PulseOffice.Drawing.Assets.Filters;
using PulseOffice.Testing;
using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round356DecodeSizeTests
{
    private static readonly UiThreadSession Session = UiThreadSession.StartNew(typeof(DeckHeadlessApp));

    [Fact]
    public Task A_picture_shown_small_is_decoded_at_its_display_width() => Session.Dispatch(() =>
    {
        var pixels = new BitmapPixels();
        using var source = pixels.Create(new BgraImage(new byte[1200 * 800 * 4], 1200, 800));
        var png = pixels.EncodePng(source);

        using var small = pixels.Decode(png, 384)!;
        using var whole = pixels.Decode(png, 2048)!;

        Assert.Equal(384, small.PixelSize.Width);
        Assert.Equal(1200, whole.PixelSize.Width);
    }, CancellationToken.None);
}
