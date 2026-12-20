using PulseOffice.Drawing.Shapes;

namespace PulseOffice.Printing.Svg;

public interface ISvgPageWriter
{
    string Page(IPrintableDocument document, int index);

    string InlinePage(IPrintableDocument document, int index, string idPrefix);
}

public sealed class SvgPageWriter(IPrintTextMeasure measure, IArcFlattener flattener, IPageImagePng png, ITextDecorationPainter decorations) : ISvgPageWriter
{
    public string Page(IPrintableDocument document, int index) => Paint(document, index, "p").Document();

    public string InlinePage(IPrintableDocument document, int index, string idPrefix) => Paint(document, index, idPrefix).Fragment();

    private SvgPageCanvas Paint(IPrintableDocument document, int index, string idPrefix)
    {
        ArgumentNullException.ThrowIfNull(document);
        var canvas = new SvgPageCanvas(document.PageSize(index), measure, flattener, png, decorations) { IdPrefix = idPrefix };
        document.PaintPage(index, canvas);
        return canvas;
    }
}
