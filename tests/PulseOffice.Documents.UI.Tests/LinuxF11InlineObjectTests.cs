using Avalonia.Input;
using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class LinuxF11InlineObjectTests
{
    [Fact]
    public Task Text_typed_after_End_follows_a_picture_ending_the_paragraph_and_Select_All_deletes_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock(document.NextId("p"), "ab")]));
        scene.Press(Key.End, RawInputModifiers.Control);
        Insert(scene, "o1");
        scene.Press(Key.End);
        scene.Type("c");

        var paragraph = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single();
        Assert.Equal("abc", paragraph.Text);
        Assert.Equal(2, paragraph.Marks.OfType<ObjectMark>().Single().Offset);

        scene.Editor.SelectAll();
        scene.Press(Key.Delete);
        Assert.Null(scene.Document.Objects.Find("o1"));
        Assert.Empty(scene.Document.Body.Blocks.OfType<ParagraphBlock>().Single().Marks.OfType<ObjectMark>());
    }, CancellationToken.None);

    [Fact]
    public Task A_picture_alone_in_its_paragraph_takes_text_after_it_and_Backspace_removes_only_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene(document => document.Body.Replace([new ParagraphBlock(document.NextId("p"), "x"), new ParagraphBlock(document.NextId("p"), string.Empty)]));
        scene.Press(Key.End, RawInputModifiers.Control);
        Insert(scene, "o2");
        scene.Type("y");
        var last = scene.Document.Body.Blocks.OfType<ParagraphBlock>().Last();
        Assert.Equal("y", last.Text);
        Assert.Equal(0, last.Marks.OfType<ObjectMark>().Single().Offset);

        scene.Press(Key.Back);
        Assert.NotNull(scene.Document.Objects.Find("o2"));
        scene.Press(Key.Back);
        Assert.Null(scene.Document.Objects.Find("o2"));
        Assert.Equal(["x", string.Empty], scene.Paragraphs);
    }, CancellationToken.None);

    private static void Insert(FolioScene scene, string id)
    {
        var size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1));
        var image = new RasterImageObject { Id = id + "i", Data = new byte[] { 1 }, MediaType = "image/png", NaturalSize = size };
        scene.Editor.Insert((documents, at) => documents.InsertObject(scene.Document, scene.History,
            new AnchoredObject(id, new AsCharacterAnchor(at.ParagraphId), new EmbeddedContent(image), size), at), "test");
    }
}
