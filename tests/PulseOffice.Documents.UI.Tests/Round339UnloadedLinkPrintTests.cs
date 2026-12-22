using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Layout.Tree;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Drawing.Assets;
using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round339UnloadedLinkPrintTests
{
    private sealed class CountingRasterizer : IEmbeddedRasterizer
    {
        public int Calls { get; private set; }

        public PageImage? Rasterize(EmbeddedObject content, LayoutRect bounds, ObjectTransform transform, out LayoutRect area, string? language = null)
        {
            Calls++;
            area = bounds;
            return null;
        }

        public PageImage? Rasterize(Avalonia.Media.Drawing drawing, LayoutRect area) => null;
    }

    [Fact]
    public void The_placeholder_of_a_picture_whose_linked_file_is_missing_is_not_printed()
    {
        var rasterizer = new CountingRasterizer();
        var surface = new CanvasSurface(null!, rasterizer, null!);

        surface.Embedded(new RasterImageObject { Id = "pic", Data = ReadOnlyMemory<byte>.Empty, MediaType = "image/png", LinkPath = "pic.png" }, new LayoutRect(0, 0, 50, 50), new ObjectTransform(0));

        Assert.Equal(0, rasterizer.Calls);
    }
}
