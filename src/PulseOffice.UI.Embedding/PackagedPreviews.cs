using PulseOffice.Foundation.Units;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;

namespace PulseOffice.UI.Embedding;

public sealed record PackagedPicture(byte[] Png, DocumentSize Size);

public interface IPackagedPreviewSource
{
    bool Reads(string fileName);

    PackagedPicture? Preview(string fileName, ReadOnlyMemory<byte> data);
}

public abstract class PrintedPreviewSource(IPrintPageRasterizer rasterizer) : IPackagedPreviewSource
{
    private const double PixelsPerPoint = 2;

    public abstract bool Reads(string fileName);

    protected abstract IPrintableDocument? Document(string fileName, Stream stream);

    public PackagedPicture? Preview(string fileName, ReadOnlyMemory<byte> data)
    {
        using var stream = new MemoryStream(data.ToArray());
        return Document(fileName, stream) is { PageCount: > 0 } document
            ? new PackagedPicture(rasterizer.Png(document, 0, PixelsPerPoint), document.PageSize(0))
            : null;
    }
}
