using PulseOffice.Foundation.Units;
using PulseOffice.Presentations;
using Xunit;

namespace PulseOffice.Presentations.Tests;

public sealed class PhotoAlbumFitTests
{
    [Fact]
    public void Photos_keep_their_aspect_ratio_centred_in_their_cell()
    {
        var size = new SlideSize(new Twip(16000), new Twip(9000));
        var frames = new PhotoAlbum().Pages(size, [2.0, 0.5], 2)[0].Frames;

        Assert.Equal(2.0, (double)frames[0].Width.Value / frames[0].Height.Value, 2);
        Assert.Equal(0.5, (double)frames[1].Width.Value / frames[1].Height.Value, 2);
        var full = new PhotoAlbum().Pages(size, [0, 0], 2)[0].Frames;
        Assert.InRange(full[1].Left.Value + full[1].Width.Value / 2 - (frames[1].Left.Value + frames[1].Width.Value / 2), -1, 1);
        Assert.InRange(full[0].Top.Value + full[0].Height.Value / 2 - (frames[0].Top.Value + frames[0].Height.Value / 2), -1, 1);
    }
}
