using PulseOffice.Documents.Editing;
using PulseOffice.Documents.UI.Scripting;
using PulseOffice.Shell;
using Xunit;

namespace PulseOffice.Documents.UI.Tests;

public sealed class FolioRecordedPlaceTests
{
    [Fact]
    public Task Recording_places_the_caret_paragraph_and_the_selection() => FolioScene.RunAsync(() =>
    {
        var scene = new FolioScene();
        scene.Type("abcdef");
        var context = new ActiveFolioContext();
        context.Attach(new FolioTarget(scene.Editor, () => default, _ => { }, () => 1, () => Task.CompletedTask, () => Task.CompletedTask, () => Task.CompletedTask));
        var paragraph = scene.Editor.Caret.ParagraphId;
        scene.Editor.Select(new DocumentPosition(paragraph, 4), new DocumentPosition(paragraph, 1));

        var step = Assert.IsType<ScriptCallStep>(Assert.Single(new FolioRecordedPlace(context).Of(scene.Document)));

        Assert.Equal(("doc", "Select"), (step.Target, step.Method));
        Assert.Equal([1.0, 1.0, 4.0], step.Arguments);
        Assert.Empty(new FolioRecordedPlace(context).Of(new object()));
        return Task.CompletedTask;
    });
}
