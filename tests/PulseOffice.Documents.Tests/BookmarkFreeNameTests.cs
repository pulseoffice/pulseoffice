using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class BookmarkFreeNameTests
{
    private readonly Fixture _f = new();

    [Fact]
    public void A_taken_stem_gets_the_first_free_number()
    {
        _f.Document.Body.Replace([new ParagraphBlock("a", "testo") { Marks = [new BookmarkMark(0, "Segnalibro", MarkEdge.Point), new BookmarkMark(1, "Segnalibro1", MarkEdge.Point)] }]);

        Assert.Equal("Segnalibro2", _f.Bookmarks.FreeName(_f.Document, "Segnalibro"));
        Assert.Equal("Altro", _f.Bookmarks.FreeName(_f.Document, "Altro"));
    }
}
