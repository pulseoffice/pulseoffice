using PulseOffice.Printing;
using Xunit;

namespace PulseOffice.Sheets.Printing.Tests;

public sealed class Round390DocumentFolderTests
{
    [Fact]
    public void The_print_options_carry_the_folder_of_a_saved_workbook()
    {
        var workbook = new Workbook();
        var sheet = workbook.AddSheet("S");
        var path = Path.Combine(PulseOffice.Testing.TestTemp.Root, "conti", "Conti.ods");

        var options = new SheetPrintOptionsFactory().For(workbook, sheet, PrintedDocumentName.Of("Conti", path)).Single();

        Assert.Equal("Conti", options.DocumentName);
        Assert.Equal(Path.GetDirectoryName(path) + Path.DirectorySeparatorChar, options.DocumentFolder);
    }
}
