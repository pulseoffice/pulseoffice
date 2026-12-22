using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class Round343TrackedReplacementOrderTests
{
    [Fact]
    public Task Typing_over_a_tracked_selection_puts_the_new_text_after_the_deleted_one() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Plain text");
        scene.Document.Changes.IsRecording = true;
        var paragraph = scene.Document.Body.Blocks.OfType<ParagraphBlock>().First();
        scene.Editor.Select(new DocumentPosition(paragraph.Id, 0), new DocumentPosition(paragraph.Id, 5));

        scene.Type("Simple");

        paragraph = scene.Document.Body.Blocks.OfType<ParagraphBlock>().First();
        Assert.Equal("Simple text", paragraph.Text);
        var deletion = Assert.Single(paragraph.Marks.OfType<ChangeMark>(), mark => mark.Edge == MarkEdge.Point);
        Assert.Equal(0, deletion.Offset);
    }, CancellationToken.None);
}
