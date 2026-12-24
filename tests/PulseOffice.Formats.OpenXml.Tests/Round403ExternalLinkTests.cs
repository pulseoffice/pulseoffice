using DocumentFormat.OpenXml.Packaging;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Engine.Operations;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round403ExternalLinkTests
{
    [Fact]
    public void An_unread_external_book_is_written_with_the_sheet_names_its_formulas_use()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0][new CellAddress(0, 0)] = new Cell { Formula = "='[/data/src.xlsx]Foglio1'.A2" };
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        stream.Position = 0;

        using var package = SpreadsheetDocument.Open(stream, false);
        var book = package.WorkbookPart!.ExternalWorkbookParts.Single().ExternalLink!.GetFirstChild<DocumentFormat.OpenXml.Spreadsheet.ExternalBook>()!;
        Assert.Equal(["Foglio1"], book.SheetNames!.Elements<DocumentFormat.OpenXml.Spreadsheet.SheetName>().Select(name => name.Val!.Value));
    }

    [Fact]
    public void A_book_named_by_its_full_path_beside_the_document_becomes_the_same_link_as_its_bare_name()
    {
        var folder = Path.GetFullPath(Path.Combine(Path.DirectorySeparatorChar + "data", "docs"));
        var workbook = Workbook.CreateDefault();
        var sheet = workbook.Sheets[0];
        sheet[new CellAddress(0, 0)] = new Cell { Formula = "='[src.xlsx]Foglio1'.A1" };
        sheet[new CellAddress(1, 0)] = new Cell { Formula = $"='[{Path.Combine(folder, "src.xlsx")}]Foglio1'.A2" };
        var links = new ExternalBookLinks();

        Assert.Equal(1, links.Localize(workbook, folder, StringComparison.Ordinal));
        Assert.Equal(["src.xlsx"], links.Uses(workbook).Select(use => use.Target));
    }
}
