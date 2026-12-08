using PulseOffice.Documents.Protection;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioCommentProtectionTests
{
    [Fact]
    public Task Comments_only_protection_accepts_a_new_comment_and_refuses_typing() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        scene.Editor.SelectAll();
        scene.Document.Protection = new DocumentProtection(DocumentRestriction.Comments, null);

        var added = !scene.Editor.Gate.RefusesComment() && scene.Editor.Change(() => scene.Editor.Services.Editor.AddComment(scene.Document, scene.History, scene.Editor.Selection, "Carla", DateTimeOffset.Now, "Nota"));
        scene.Type("x");

        Assert.True(added);
        Assert.Single(scene.Document.Comments.All);
        Assert.Equal("Testo", scene.Paragraphs[0]);
    }, CancellationToken.None);

    [Fact]
    public Task Read_only_protection_refuses_a_new_comment() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Testo");
        scene.Editor.SelectAll();
        scene.Document.Protection = new DocumentProtection(DocumentRestriction.ReadOnly, null);

        var added = !scene.Editor.Gate.RefusesComment() && scene.Editor.Change(() => scene.Editor.Services.Editor.AddComment(scene.Document, scene.History, scene.Editor.Selection, "Carla", DateTimeOffset.Now, "Nota"));

        Assert.False(added);
        Assert.Empty(scene.Document.Comments.All);
    }, CancellationToken.None);

    [Fact]
    public Task Backspace_over_a_protected_field_reports_why_it_is_refused() => FolioScene.Session.Dispatch(() =>
    {
        var scene = new FolioScene();
        scene.Type("Data ");
        var id = scene.Document.Body.Blocks.OfType<PulseOffice.Documents.Blocks.ParagraphBlock>().First().Id;
        scene.Editor.Change(() => scene.Editor.Services.Editor.InsertField(scene.Document, scene.History, new PulseOffice.Documents.Editing.DocumentPosition(id, 5), PulseOffice.Text.Rich.TextFieldKind.Date, "08/12"));
        scene.Document.Marks = scene.Document.Marks with { Fields = true };
        scene.Editor.PlaceCaret(new PulseOffice.Documents.Editing.DocumentPosition(id, 10), false);
        var verdicts = new List<EditVerdict>();
        scene.Editor.Refused += (_, verdict) => verdicts.Add(verdict);

        scene.Editor.Backspace();

        Assert.Equal("Data 08/12", scene.Paragraphs[0]);
        Assert.Equal([EditVerdict.ProtectedMarks], verdicts);
    }, CancellationToken.None);
}
