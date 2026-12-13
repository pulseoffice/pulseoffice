using PulseOffice.Documents.Layout.Flow;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Formats;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Embedding;

namespace PulseOffice.Documents.UI.Exchange;

public sealed class TextPreviewSource(ITextDocumentFormatRegistry formats, IPrintLayouts paginated, IFolioPrintables printables, IPrintPageRasterizer rasterizer)
    : PrintedPreviewSource(rasterizer)
{
    public override bool Reads(string fileName) => formats.ReaderFor(fileName) is not null;

    protected override IPrintableDocument? Document(string fileName, Stream stream) =>
        formats.Read(fileName, stream).Value is { } text ? printables.From(paginated.Layout(text), text, printComments: false) : null;
}
