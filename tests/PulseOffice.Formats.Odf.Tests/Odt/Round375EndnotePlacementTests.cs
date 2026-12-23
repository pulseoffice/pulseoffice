using PulseOffice.Documents;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Styles;
using PulseOffice.Formats.Odf.Odt;
using Xunit;

namespace PulseOffice.Formats.Odf.Tests.Odt;

public sealed class Round375EndnotePlacementTests
{
    [Fact]
    public void Endnotes_at_each_section_end_survive_a_document_without_section_blocks()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        document.Notes.EndnoteSettings = document.Notes.EndnoteSettings with { Placement = NotePlacement.SectionEnd };
        using var stream = new MemoryStream();
        Assert.True(new OdtWriter().Write(document, stream).Succeeded);
        stream.Position = 0;

        var read = new OdtReader().Read(stream).Value!;

        Assert.Equal(NotePlacement.SectionEnd, read.Notes.EndnoteSettings.Placement);
    }
}
