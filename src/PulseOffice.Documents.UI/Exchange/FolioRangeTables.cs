using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Exchange;

namespace PulseOffice.Documents.UI.Exchange;

public interface IFolioRangeTables
{
    DocumentFragment? Table(CellRangeContent grid, SheetRangeLink link);
}

public sealed class FolioRangeTables(IFolioRichTransfer richText, ICellGridConversions grids) : IFolioRangeTables
{
    public DocumentFragment? Table(CellRangeContent grid, SheetRangeLink link)
    {
        if (richText.ImportHtml(grids.Html(grid)) is not { } fragment) return null;
        if (fragment.Blocks.Blocks.OfType<TableBlock>().FirstOrDefault() is not { } table) return null;
        table.RangeLink = link;
        return fragment;
    }
}
