using PulseOffice.Foundation.Pages;

namespace PulseOffice.Printing;

public sealed class BlankPrintableDocument(PageSetup setup) : IPrintableDocument
{
    public PageSetup Setup => setup;

    public int PageCount => 1;

    public void PaintPage(int index, IPageCanvas canvas)
    {
    }
}
