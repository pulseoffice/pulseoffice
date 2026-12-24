using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using PulseOffice.UI.Controls.Objects;

namespace PulseOffice.Documents.UI.Editing;

public interface IFolioImages
{
    bool Insert(FolioEditor editor, byte[] data, string mediaType, string name, string? linkPath = null);

    bool Paste(FolioEditor editor, byte[] png, DocumentSize? shown);

    AnchoredObject? Build(TextDocument document, string paragraphId, byte[] data, string mediaType, string name);
}

public sealed class FolioImages(IBitmapPixels pixels, IImageExtents extents, IFolioCaretRoom room) : IFolioImages
{
    private readonly ImageBounds _bounds = new(new DocumentSize(Twip.FromCentimeters(16), Twip.FromCentimeters(24)), Twip.FromCentimeters(1));

    public bool Insert(FolioEditor editor, byte[] data, string mediaType, string name, string? linkPath = null)
    {
        if (editor.ReadOnly() || data.Length == 0) return false;
        return Build(editor.Document, editor.Caret.ParagraphId, data, mediaType, name, null, room.Within(editor, _bounds), linkPath) is { } built && Place(editor, built);
    }

    public bool Paste(FolioEditor editor, byte[] png, DocumentSize? shown) =>
        !editor.ReadOnly() && Build(editor.Document, editor.Caret.ParagraphId, png, "image/png", "image.png", shown, room.Within(editor, _bounds)) is { } built && Place(editor, built);

    private bool Place(FolioEditor editor, AnchoredObject built) =>
        editor.Insert((documents, at) => documents.InsertObject(editor.Document, editor.History,
            new AnchoredObject(built.Id, new AsCharacterAnchor(at.ParagraphId), built.Content, built.Size), at), "insert-image");

    public AnchoredObject? Build(TextDocument document, string paragraphId, byte[] data, string mediaType, string name) =>
        Build(document, paragraphId, data, mediaType, name, null, _bounds);

    private AnchoredObject? Build(TextDocument document, string paragraphId, byte[] data, string mediaType, string name, DocumentSize? shown, ImageBounds bounds, string? linkPath = null)
    {
        if (data.Length == 0) return null;
        using var decoded = pixels.Decode(data);
        if (decoded is null) return null;
        var (pixelWidth, pixelHeight) = (decoded.PixelSize.Width, decoded.PixelSize.Height);
        var size = extents.Natural(pixelWidth, pixelHeight, bounds, shown);
        var raster = new RasterImageObject
        {
            Id = document.NextId("img"),
            Data = data,
            MediaType = mediaType,
            LinkPath = linkPath,
            PixelWidth = pixelWidth,
            PixelHeight = pixelHeight,
            Name = name,
            NaturalSize = size,
        };
        return new AnchoredObject(document.NextId("o"), new AsCharacterAnchor(paragraphId), new EmbeddedContent(raster), size);
    }
}
