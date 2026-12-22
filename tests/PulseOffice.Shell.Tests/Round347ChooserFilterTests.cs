using PulseOffice.Platform;
using Xunit;

namespace PulseOffice.Shell.Tests;

public sealed class Round347ChooserFilterTests
{
    [Fact]
    public void A_document_chooser_starts_with_every_supported_format()
    {
        var texts = new FakeTextCatalog();
        texts.Add("dialog.open.allSupported", "All supported documents");
        IReadOnlyList<FileFilter> formats = [new("OpenDocument Text", [".odt"]), new("Word", [".docx", ".DOCX"])];

        var filters = new FileChooserFilters(texts).WithAllSupported(formats);

        Assert.Equal("All supported documents", filters[0].Name);
        Assert.Equal([".odt", ".docx"], filters[0].Extensions);
        Assert.Equal(formats, filters.Skip(1));
    }
}
