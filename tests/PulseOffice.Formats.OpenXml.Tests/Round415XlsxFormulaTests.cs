using System.IO.Compression;
using PulseOffice.Sheets;
using PulseOffice.Sheets.Addressing;
using PulseOffice.Sheets.Values;
using Xunit;

namespace PulseOffice.Formats.OpenXml.Tests;

public sealed class Round415XlsxFormulaTests
{
    private static (Workbook Read, string Sheet, string Book) Saved(Workbook workbook)
    {
        using var stream = new MemoryStream();
        new XlsxWriter().Write(workbook, stream);
        using var archive = new ZipArchive(new MemoryStream(stream.ToArray()));
        string Text(string part)
        {
            using var reader = new StreamReader(archive.GetEntry(part)!.Open());
            return reader.ReadToEnd();
        }

        return (new XlsxReader().Read(new MemoryStream(stream.ToArray())).Value!, Text(archive.Entries.Single(entry => entry.FullName.Contains("/worksheets/", StringComparison.Ordinal) && entry.FullName.EndsWith(".xml", StringComparison.Ordinal)).FullName), Text("xl/workbook.xml"));
    }

    [Fact]
    public void An_unreadable_formula_is_written_as_an_error_and_its_text_comes_back()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0][CellAddress.First] = new Cell { Formula = "=1+*2", Value = CellValue.FromError(CellError.Name) };
        workbook.Sheets[0][new CellAddress(1, 0)] = new Cell { Formula = "=1+2", Value = CellValue.Number(3) };

        var (read, sheet, _) = Saved(workbook);

        Assert.Single(System.Text.RegularExpressions.Regex.Matches(sheet, "<[a-z]*:?f>"));
        Assert.Equal("=1+*2", read.Sheets[0][CellAddress.First].Formula);
        Assert.Equal(CellError.Name, read.Sheets[0][CellAddress.First].Value.Error);
        Assert.Contains(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX254");
    }

    [Fact]
    public void A_formula_of_another_application_that_cannot_be_read_stays_as_it_was()
    {
        var workbook = Workbook.CreateDefault();
        workbook.Sheets[0][CellAddress.First] = new Cell { Formula = "=1+*2", Value = CellValue.FromError(CellError.Name), IsForeignFormula = true };

        var (read, sheet, _) = Saved(workbook);

        Assert.Contains("f>1+*2</", sheet, StringComparison.Ordinal);
        Assert.True(read.Sheets[0][CellAddress.First].IsForeignFormula);
        Assert.DoesNotContain(new XlsxSpreadsheetWriter().CheckFidelity(workbook).Losses, loss => loss.Code == "XLSX254");
    }

    [Theory]
    [InlineData(WorkbookLinkUpdates.Ask, false)]
    [InlineData(WorkbookLinkUpdates.Never, true)]
    [InlineData(WorkbookLinkUpdates.Always, true)]
    public void The_choice_about_updating_links_is_kept(WorkbookLinkUpdates updates, bool written)
    {
        var workbook = Workbook.CreateDefault();
        workbook.ExternalBooks.Updates = updates;

        var (read, _, book) = Saved(workbook);

        Assert.Equal(updates, read.ExternalBooks.Updates);
        Assert.Equal(written, book.Contains("updateLinks=", StringComparison.Ordinal));
    }
}
