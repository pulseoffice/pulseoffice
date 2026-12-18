using PulseOffice.Documents.Blocks;
using PulseOffice.Documents.Editing;
using PulseOffice.Documents.Marks;
using PulseOffice.Documents.Objects;
using PulseOffice.Documents.UI.Editing;
using PulseOffice.Drawing.Assets;
using PulseOffice.Foundation.Units;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioInlineObjectStopTests
{
    private static FolioScene PictureFirst()
    {
        var size = new DocumentSize(Twip.FromCentimeters(2), Twip.FromCentimeters(1));
        var image = new RasterImageObject { Id = "img", Data = new byte[] { 1 }, MediaType = "image/png", NaturalSize = size };
        var scene = new FolioScene(document =>
        {
            document.Body.Replace([new ParagraphBlock("p", "text") { Marks = [new ObjectMark(0, "o1")] }]);
            document.Objects.Add(new AnchoredObject("o1", new AsCharacterAnchor("p"), new EmbeddedContent(image), size));
        });
        scene.Editor.Reflow();
        return scene;
    }

    private static int ObjectOffset(FolioScene scene) =>
        scene.Document.Body.Blocks.OfType<ParagraphBlock>().SelectMany(paragraph => paragraph.Marks).OfType<ObjectMark>().Single().Offset;

    [Fact]
    public Task Left_from_after_the_object_stops_before_it_and_typing_goes_before_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = PictureFirst();
        scene.Editor.PlaceCaret(new DocumentPosition("p", 0), false);

        scene.Editor.Move(CaretMotion.Left, false);
        Assert.True(scene.Editor.CaretBeforeObject);
        scene.Type("ab");

        Assert.Equal("abtext", scene.Paragraphs[0]);
        Assert.Equal(2, ObjectOffset(scene));
        Assert.True(scene.Editor.CaretBeforeObject);
        scene.History.Undo();
        Assert.Equal("text", scene.Paragraphs[0]);
        Assert.Equal(0, ObjectOffset(scene));
    }, CancellationToken.None);

    [Fact]
    public Task Right_from_before_the_object_steps_over_it() => FolioScene.Session.Dispatch(() =>
    {
        var scene = PictureFirst();
        scene.Editor.PlaceCaret(new DocumentPosition("p", 0), false);
        scene.Editor.Move(CaretMotion.Left, false);

        scene.Editor.Move(CaretMotion.Right, false);

        Assert.False(scene.Editor.CaretBeforeObject);
        Assert.Equal(0, scene.Editor.Caret.Offset);
    }, CancellationToken.None);

    [Fact]
    public Task Typing_over_a_selected_inline_picture_replaces_it_in_one_step() => FolioScene.Session.Dispatch(() =>
    {
        var scene = PictureFirst();
        scene.Editor.SelectObject("o1");
        var steps = scene.History.DoneDescriptions.Count;

        Assert.True(scene.Editor.Objects.ReplaceWithText("x"));

        Assert.Equal("xtext", scene.Paragraphs[0]);
        Assert.Null(scene.Document.Objects.Find("o1"));
        Assert.Equal(steps + 1, scene.History.DoneDescriptions.Count);
        scene.History.Undo();
        Assert.NotNull(scene.Document.Objects.Find("o1"));
        Assert.Equal("text", scene.Paragraphs[0]);
    }, CancellationToken.None);

    [Fact]
    public Task End_with_a_selected_inline_picture_leaves_it_for_the_text() => FolioScene.Session.Dispatch(() =>
    {
        var scene = PictureFirst();
        scene.Editor.SelectObject("o1");

        Assert.True(scene.Editor.Objects.LeaveToText());
        scene.Editor.Move(CaretMotion.LineEnd, false);

        Assert.Null(scene.Editor.SelectedObjectId);
        Assert.Equal(4, scene.Editor.Caret.Offset);
    }, CancellationToken.None);
}
