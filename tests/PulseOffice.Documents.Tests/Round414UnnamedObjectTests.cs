using PulseOffice.Document.Embedding;
using PulseOffice.Documents.Accessibility;
using PulseOffice.Documents.Annotations;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Clipboard;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.Styles;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.Tests;

public sealed class Round414UnnamedObjectTests
{
    [Fact]
    public void A_missing_alternative_text_never_reports_the_internal_id_of_the_object()
    {
        var fixture = new Fixture();
        var document = fixture.Document;
        document.Objects.Add(new AnchoredObject("object-fragment-1", new AsCharacterAnchor(fixture.First.Id),
            new EmbeddedContent(new ShapeObject { Id = "object-fragment-1", Shape = ShapeKind.Rectangle }), new DocumentSize(Twip.FromCentimeters(1), Twip.FromCentimeters(1))));

        var issue = Assert.Single(new AlternativeTextRule(new AlternativeTextCheck()).Check(document));

        Assert.Equal("object-fragment-1", issue.ObjectId);
        Assert.Null(issue.Detail);
    }
}
