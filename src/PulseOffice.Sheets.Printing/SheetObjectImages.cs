using PulseOffice.Document.Embedding;
using PulseOffice.Foundation.Units;
using PulseOffice.Printing;

namespace PulseOffice.Sheets.Printing;

public sealed record SheetObjectImage(PageImage Image, DocumentRect Area);

public interface ISheetObjectImages
{
    SheetObjectImage? Image(EmbeddedObject content, DocumentRect bounds);

    bool Paint(IPageCanvas canvas, EmbeddedObject content, DocumentRect bounds) => false;
}

public sealed class NoSheetObjectImages : ISheetObjectImages
{
    public SheetObjectImage? Image(EmbeddedObject content, DocumentRect bounds) => null;
}
