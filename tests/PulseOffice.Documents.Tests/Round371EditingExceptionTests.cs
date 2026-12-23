using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Indexes;
using PulseOffice.Documents.Protection;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round371EditingExceptionTests
{
    private readonly Fixture _f = new();

    [Fact]
    public void An_exception_inside_a_paragraph_allows_edits_only_between_its_marks()
    {
        _f.Type("uno due tre", "quattro");
        var exceptions = new EditingExceptions(_f.Tree, _f.Stories, _f.Text);
        exceptions.Add(_f.Document, _f.History, new DocumentRange(_f.At(0, 8), _f.At(0, 11)));
        _f.Document.Protection = new DocumentProtection(DocumentRestriction.ReadOnly, null);
        var guard = new EditGuard(new GeneratedRegions(_f.Tree), _f.Trails, exceptions);

        Assert.Equal(EditVerdict.ProtectedDocument, guard.Check(_f.Document, DocumentRange.At(_f.At(0, 0))));
        Assert.Equal(EditVerdict.Allowed, guard.Check(_f.Document, DocumentRange.At(_f.At(0, 9))));
        Assert.Equal(EditVerdict.Allowed, guard.Check(_f.Document, new DocumentRange(_f.At(0, 8), _f.At(0, 11))));
        Assert.Equal(EditVerdict.ProtectedDocument, guard.Check(_f.Document, new DocumentRange(_f.At(0, 4), _f.At(0, 9))));
        Assert.Equal(EditVerdict.ProtectedDocument, guard.Check(_f.Document, DocumentRange.At(_f.At(1, 0))));
        Assert.Equal([(8, 11)], exceptions.Spans(_f.Document)[_f.Paragraph(0).Id]);
    }
}
