using PulseOffice.UI.Controls.Objects;
using Xunit;

namespace PulseOffice.Presentations.UI.Tests;

public sealed class Round388PhotoAlbumFilesTests
{
    [Fact]
    public void The_shared_image_list_reads_tiff_and_webp()
    {
        IRasterImageFiles files = new RasterImageFiles(null!, null!, null!, null!, null!, null!, null!, null!, null!);

        Assert.Contains(".tiff", files.ReadableExtensions);
        Assert.Contains(".webp", files.ReadableExtensions);
    }
}
