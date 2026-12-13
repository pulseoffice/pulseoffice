using PulseOffice.Formats;
using PulseOffice.Printing;
using PulseOffice.UI.Controls.Printing;
using PulseOffice.UI.Embedding;

namespace PulseOffice.Presentations.UI.Exchange;

public sealed class SlidePreviewSource(IPresentationFormatRegistry formats, IDeckPublisher publisher, IPrintPageRasterizer rasterizer) : PrintedPreviewSource(rasterizer)
{
    public override bool Reads(string fileName) => formats.ReaderFor(fileName) is not null;

    protected override IPrintableDocument? Document(string fileName, Stream stream) =>
        formats.Read(fileName, stream).Value is { Slides.Count: > 0 } deck ? publisher.BuildExportable(deck, DeckExportLayout.Slides) : null;
}
