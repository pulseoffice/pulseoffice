using PulseOffice.Documents.Styles;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Documents.UI.Rendering;
using PulseOffice.Text.Rich;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class QueueF2VisitedLinkTests
{
    [Fact]
    public void Only_visited_links_take_the_visited_style_colour()
    {
        var document = new TextDocument(new DefaultStyleSheetFactory().Create());
        var visited = new FolioVisitedLinks();
        var raised = 0;
        visited.Changed += (_, _) => raised++;

        Assert.Same(PageMarks.None, visited.Apply(PageMarks.None, document));
        visited.Visit("https://a.it");
        visited.Visit("https://a.it");
        var marks = visited.Apply(PageMarks.None, document);

        Assert.Equal(1, raised);
        Assert.Equal(DefaultLinkCharacter.VisitedColor, marks.LinkInk!(new TextRun("a") { Hyperlink = "https://a.it" }));
        Assert.Null(marks.LinkInk!(new TextRun("b") { Hyperlink = "https://b.it" }));
    }
}
