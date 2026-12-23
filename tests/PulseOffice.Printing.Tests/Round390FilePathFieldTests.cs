using System.Globalization;
using Xunit;

namespace PulseOffice.Printing.Tests;

public sealed class Round390FilePathFieldTests
{
    private readonly IHeaderFooterFields _fields = new HeaderFooterFields(CultureInfo.InvariantCulture);

    [Fact]
    public void The_path_code_prints_the_folder_and_the_name_code_the_name()
    {
        var name = PrintedDocumentName.Of("Conti", Path.Combine(PulseOffice.Testing.TestTemp.Root, "conti", "Conti.ods"));
        var context = new PageContext(1, 1, name.Name, "S", DateTimeOffset.UnixEpoch, name.Folder);

        Assert.Equal(Path.Combine(PulseOffice.Testing.TestTemp.Root, "conti") + Path.DirectorySeparatorChar + "Conti", _fields.Expand("&Z&F", context));
    }

    [Fact]
    public void An_unsaved_document_has_no_folder()
    {
        PrintedDocumentName name = "Senza titolo";

        Assert.Equal(string.Empty, name.Folder);
        Assert.Equal("Senza titolo", _fields.Expand("&Z&F", new PageContext(1, 1, name.Name, "S", DateTimeOffset.UnixEpoch, name.Folder)));
    }
}
