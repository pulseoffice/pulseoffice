using System.Globalization;
using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Commands;
using PulseOffice.Drawing.Assets;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using PulseOffice.UI.Controls.Services;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round349ExportPicturesTests
{
    [Fact]
    public void A_drawn_object_is_exported_as_its_picture_and_the_document_is_left_alone()
    {
        var document = new TextDocument();
        var size = new DocumentSize(Twip.FromCentimeters(4), Twip.FromCentimeters(3));
        document.Objects.Add(new AnchoredObject("o1", new ParagraphAnchor("p"), new EmbeddedContent(new ShapeObject { Id = "s", Shape = ShapeKind.Rectangle }), size));

        var exported = new FolioExportPictures(new Pictures(), new TextCultures(CultureInfo.InvariantCulture)).AsPictures(document);

        var picture = Assert.IsType<RasterImageObject>(Assert.IsType<EmbeddedContent>(exported.Objects.Find("o1")!.Content).Value);
        Assert.Equal("image/png", picture.MediaType);
        Assert.IsType<ShapeObject>(Assert.IsType<EmbeddedContent>(document.Objects.Find("o1")!.Content).Value);
    }

    private sealed class Pictures : IEmbeddedObjectPicture
    {
        public byte[]? Png(EmbeddedObject content, DocumentSize size, CultureInfo culture) => [137, 80, 78, 71];
    }
}
