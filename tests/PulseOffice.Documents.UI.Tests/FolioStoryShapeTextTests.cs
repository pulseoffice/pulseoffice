using Microsoft.Extensions.DependencyInjection;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Shapes;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioStoryShapeTextTests
{
    [Fact]
    public Task Text_Attributes_reads_and_writes_back_the_story_of_a_story_backed_shape() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        var first = scene.Document.Body.Blocks.OfType<ParagraphBlock>().First().Id;
        var story = new BlockContainer([new ParagraphBlock(scene.Document.NextId("p"), "Hello", null)]);
        var size = new DocumentSize(Twip.FromPoints(80), Twip.FromPoints(60));
        scene.Document.Objects.Add(new AnchoredObject("s1", new ParagraphAnchor(first), new EmbeddedContent(new ShapeObject { Id = "s1", Shape = ShapeKind.Rectangle }, story), size));
        scene.Editor.SelectObject("s1");
        var objects = scene.Services.GetRequiredService<IFolioObjectEditing>();

        Assert.Equal("Hello", objects.StoryText(scene.Editor));
        Assert.True(objects.ReplaceWithStoryText(scene.Editor, value => value, "One\nTwo"));

        var written = Assert.IsType<EmbeddedContent>(scene.Document.Objects.Find("s1")!.Content).Story!;
        Assert.Equal(["One", "Two"], written.Blocks.OfType<ParagraphBlock>().Select(paragraph => paragraph.Text));
        scene.History.Undo();
        Assert.Equal("Hello", Assert.IsType<EmbeddedContent>(scene.Document.Objects.Find("s1")!.Content).Story!.Blocks.OfType<ParagraphBlock>().Single().Text);
    }, CancellationToken.None);
}
